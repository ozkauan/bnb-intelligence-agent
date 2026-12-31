namespace BNBIntelligence {
 // Gerado por atualizador\embutir.ps1. Nao edite aqui.
 static partial class Updater {
  static readonly string Script=@"# BNB-Atualizador/2 - somente simulacao (paper trading). Texto apenas em ASCII: o PowerShell 5.1 le este arquivo sem BOM.
# Teste: abre o autoteste da versao local. Rollback: volta a versao anterior. Verificar: confere se este arquivo funciona nesta pasta, sem mudar nada.
param([switch]$Teste,[switch]$Rollback,[switch]$Verificar,[string]$Pasta=$PSScriptRoot)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$root=[IO.Path]::GetFullPath($Pasta)
Set-Location -LiteralPath $root

# Limites. O codigo e o pacote compactado tem tetos separados, e os dois tamanhos exatos vem no manifesto assinado.
$MaxCodigo=16777216;$MaxPacote=6291456;$MaxManifesto=16384
$MaxCanal1=4194304;$MaxCodigo1=2097152 # canal antigo, so quando o novo ainda nao existe
$PrazoPacote=180;$PrazoCompilar=180;$PrazoTeste=60;$Folga=67108864

$source=Join-Path $root 'Agent.cs'
$exe=Join-Path $root 'BNB-Intelligence-App.exe'
$state=Join-Path $root '.atualizador'
$log=Join-Path $state 'log.txt'
$backup=Join-Path $state 'anterior.cs'
$high=Join-Path $state 'maior-versao.txt'
$cfgPath=Join-Path $state 'canal.json'
$keyPath=Join-Path $state 'publica.xml'
$built=Join-Path $state 'compilado.json' # hashes do codigo e do programa da ultima compilacao: iguais, nao compila de novo
$swap=Join-Path $state 'troca'           # troca em andamento. Com pronto.json, ela termina na proxima abertura
$ready=Join-Path $swap 'pronto.json'
$utf8=New-Object Text.UTF8Encoding($false)

function Log($msg){
    $line=""$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $msg""
    Write-Host $line
    try{Add-Content -LiteralPath $log -Value $line -Encoding UTF8}catch{Write-Host 'Nao foi possivel gravar o registro.'}
}
function Write-Safe([string]$path,[byte[]]$bytes){
    $fs=New-Object IO.FileStream($path,[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try{$fs.Write($bytes,0,$bytes.Length);$fs.Flush($true)}finally{$fs.Dispose()}
}
function Write-Atomic([string]$path,[byte[]]$bytes){
    $tmp=$path+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
    try{
        Write-Safe $tmp $bytes
        if([IO.File]::Exists($path)){[IO.File]::Replace($tmp,$path,[NullString]::Value)}else{[IO.File]::Move($tmp,$path)}
    }finally{if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
}
function Hash-File([string]$path){
    if(![IO.File]::Exists($path)){return ''}
    $sha=[Security.Cryptography.SHA256]::Create();$fs=[IO.File]::OpenRead($path)
    try{([BitConverter]::ToString($sha.ComputeHash($fs))).Replace('-','').ToLowerInvariant()}finally{$fs.Dispose();$sha.Dispose()}
}
function Read-Json([string]$path){$utf8.GetString([IO.File]::ReadAllBytes($path))|ConvertFrom-Json}
function To-Bytes($value){return ,$utf8.GetBytes(($value|ConvertTo-Json -Compress))}

# ---- Rede
# Baixa para um arquivo, sem seguir redirecionamento. Devolve $false so quando o endereco nao existe (404).
function Download([string]$url,[string]$path,[long]$limit,[int]$seconds){
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    $req=[Net.HttpWebRequest]::Create($url)
    $req.AllowAutoRedirect=$false;$req.Timeout=9000;$req.ReadWriteTimeout=9000;$req.UserAgent='BNB-Agent-Updater/2'
    $clock=[Diagnostics.Stopwatch]::StartNew()
    try{$resp=$req.GetResponse()}catch{
        $web=$_.Exception;while($web -and $web -isnot [Net.WebException]){$web=$web.InnerException}
        if($web -and $web.Response -and [int]$web.Response.StatusCode -eq 404){$web.Response.Dispose();return $false}
        throw
    }
    try{
        if([int]$resp.StatusCode -ne 200){throw ""Resposta inesperada do canal: $([int]$resp.StatusCode).""}
        if($resp.ContentLength -gt $limit){throw 'Resposta grande demais.'}
        $in=$resp.GetResponseStream();$out=New-Object IO.FileStream($path,[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try{
            $buffer=New-Object byte[] 65536;$total=0L
            while(($n=$in.Read($buffer,0,$buffer.Length)) -gt 0){
                $total+=$n
                if($total -gt $limit){throw 'Resposta grande demais.'}
                if($clock.Elapsed.TotalSeconds -gt $seconds){throw 'Download demorou demais.'}
                $out.Write($buffer,0,$n)
            }
        }finally{$out.Dispose();$in.Dispose()}
        if($resp.ContentLength -ge 0 -and $total -ne $resp.ContentLength){throw 'Download incompleto.'}
    }finally{$resp.Dispose()}
    return $true
}
# Descompacta sem nunca escrever mais do que o tamanho assinado.
function Expand-Gzip([string]$from,[string]$to,[long]$size){
    $in=[IO.File]::OpenRead($from);$zip=New-Object IO.Compression.GZipStream($in,[IO.Compression.CompressionMode]::Decompress)
    $out=New-Object IO.FileStream($to,[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try{
        $buffer=New-Object byte[] 65536;$total=0L
        while(($n=$zip.Read($buffer,0,$buffer.Length)) -gt 0){
            $total+=$n
            if($total -gt $size){throw 'Pacote maior que o tamanho assinado.'}
            $out.Write($buffer,0,$n)
        }
    }finally{$out.Dispose();$zip.Dispose();$in.Dispose()}
    if($total -ne $size){throw 'Pacote menor que o tamanho assinado.'}
}

# ---- Assinatura e manifesto
function Open-Manifest($envelope,[int]$format){
    [byte[]]$bytes=[Convert]::FromBase64String([string]$envelope.manifest)
    [byte[]]$sig=[Convert]::FromBase64String([string]$envelope.signature)
    if($bytes.Length -gt 4096 -or $sig.Length -gt 1024){throw 'Manifesto invalido.'}
    $rsa=New-Object Security.Cryptography.RSACryptoServiceProvider
    try{
        $rsa.PersistKeyInCsp=$false
        $rsa.FromXmlString([IO.File]::ReadAllText($keyPath))
        if(!$rsa.VerifyData($bytes,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'),$sig)){throw 'Assinatura digital INVALIDA.'}
    }finally{$rsa.Dispose()}
    $m=$utf8.GetString($bytes)|ConvertFrom-Json
    $limit=$(if($format -eq 1){$MaxCodigo1}else{$MaxCodigo})
    if([string]$m.format -cne [string]$format -or [string]$m.product -cne 'BNB-Intelligence-Agent' -or [string]$m.mode -cne 'paper-only'){throw 'Manifesto incompativel.'}
    if([string]$m.version -cnotmatch '^[1-9][0-9]{0,8}$' -or [string]$m.sha256 -cnotmatch '^[0-9a-f]{64}$'){throw 'Manifesto incompativel.'}
    if([string]$m.size -cnotmatch '^[1-9][0-9]{0,8}$' -or [long]$m.size -gt $limit){throw 'Codigo acima do limite deste atualizador.'}
    if($format -eq 2 -and ([string]$m.gzip_sha256 -cnotmatch '^[0-9a-f]{64}$' -or [string]$m.gzip_size -cnotmatch '^[1-9][0-9]{0,8}$' -or [long]$m.gzip_size -gt $MaxPacote)){throw 'Manifesto incompativel.'}
    return $m
}
# A maior versao ja instalada. Sem o registro, vale o numero que o codigo local diz ter. Registro ilegivel nunca vira zero.
function Local-Version{
    $code=500L;$m=[regex]::Match([IO.File]::ReadAllText($source,$utf8),'BuildNumber=""([0-9]{1,9})""')
    if($m.Success){$code=[long]$m.Groups[1].Value}
    if(![IO.File]::Exists($high)){return [Math]::Max(500L,$code)}
    $text=[IO.File]::ReadAllText($high).Trim()
    if($text -cnotmatch '^[0-9]{1,9}$'){throw 'maior-versao.txt ilegivel. Nada foi baixado.'}
    return [Math]::Max([long]$text,$code)
}

# ---- Compilacao e autoteste
function Run-Limited([string]$file,[string]$arguments,[int]$seconds,[string]$what){
    $info=New-Object Diagnostics.ProcessStartInfo($file,$arguments)
    $info.UseShellExecute=$false;$info.WorkingDirectory=$root
    $p=[Diagnostics.Process]::Start($info)
    try{
        if(!$p.WaitForExit($seconds*1000)){try{$p.Kill();$null=$p.WaitForExit(5000)}catch{};throw ""$what excedeu $seconds segundos.""}
        return $p.ExitCode
    }finally{$p.Dispose()}
}
function Find-Compiler{
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if(![IO.File]::Exists($csc)){throw 'Compilador .NET Framework x64 nao encontrado.'}
    return $csc
}
function Compile([string]$src,[string]$out){
    $csc=Find-Compiler;$fx=Split-Path $csc
    $list=@('/nologo','/codepage:65001','/langversion:5','/target:winexe','/platform:x64','/optimize+',('/out:""'+$out+'""'),'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
    foreach($ref in @('UIAutomationClient','UIAutomationTypes','WindowsBase')){$list+=('/r:""'+(Join-Path $fx ('WPF\'+$ref+'.dll'))+'""')}
    $list+=('""'+$src+'""')
    if((Run-Limited $csc ($list -join ' ') $PrazoCompilar 'Compilacao') -ne 0 -or ![IO.File]::Exists($out)){throw 'Compilacao falhou.'}
}
function Test-Quiet([string]$path){if((Run-Limited $path '--self-test-quiet' $PrazoTeste 'Auto-teste') -ne 0){throw 'Auto-teste falhou.'}}
function Remember-Build{Write-Atomic $built (To-Bytes @{cs=(Hash-File $source);exe=(Hash-File $exe)})}

# ---- Troca dos arquivos. Tudo fica pronto e conferido em .atualizador\troca antes de tocar na versao em uso.
function Complete-Swap{
    $r=Read-Json $ready;$cs=Join-Path $swap 'novo.cs';$app=Join-Path $swap 'novo.exe';$old=Join-Path $swap 'velho.cs'
    if((Hash-File $cs) -cne $r.cs -or (Hash-File $app) -cne $r.exe -or (Hash-File $old) -cne $r.velho){throw 'Arquivos da troca nao conferem.'}
    if(@($r.cs,$r.velho) -cnotcontains (Hash-File $source)){throw 'O codigo local mudou depois da troca comecar.'}
    Write-Atomic $source ([IO.File]::ReadAllBytes($cs))
    Write-Atomic $exe ([IO.File]::ReadAllBytes($app))
    if($r.versao -gt 0){
        Write-Atomic $backup ([IO.File]::ReadAllBytes($old))
        Write-Atomic $high ($utf8.GetBytes([string]$r.versao))
    }
    try{Remember-Build}catch{} # sem ele, a proxima abertura so compila de novo
    [IO.File]::Delete($ready);Remove-Item -LiteralPath $swap -Recurse -Force -ErrorAction SilentlyContinue
}
function High-Text{if([IO.File]::Exists($high)){[IO.File]::ReadAllText($high).Trim()}else{''}}
# Desfaz: volta o codigo, o programa, o numero e a versao anterior guardada. O registro da troca so sai depois disso.
function Undo-Swap{
    $old=Join-Path $swap 'velho.cs';$oldExe=Join-Path $swap 'velho.exe';$kept=Join-Path $swap 'guardado.cs'
    if([IO.File]::Exists($ready)){
        $r=Read-Json $ready
        if((Hash-File $old) -ceq $r.velho -and (Hash-File $source) -cne $r.velho -and (@($r.cs,'') -ccontains (Hash-File $source))){Write-Atomic $source ([IO.File]::ReadAllBytes($old))}
        # Sem isto, a versao que nao entrou ficaria marcada como instalada e nunca mais seria oferecida.
        if($r.versao -gt 0 -and (High-Text) -ceq [string]$r.versao){if($r.maior){Write-Atomic $high ($utf8.GetBytes($r.maior))}else{[IO.File]::Delete($high)}}
        # Sem isto, a versao em uso ficaria no lugar da anterior, e nao haveria mais para onde voltar.
        if($r.versao -gt 0 -and (Hash-File $backup) -cne $r.guardado -and (@($r.velho,'') -ccontains (Hash-File $backup))){
            if(!$r.guardado){[IO.File]::Delete($backup)}
            elseif((Hash-File $kept) -ceq $r.guardado){Write-Atomic $backup ([IO.File]::ReadAllBytes($kept))}
            else{Log 'A copia da versao anterior guardada nao confere, e nao foi devolvida.'}
        }
        if($r.velho_exe -and (Hash-File $oldExe) -ceq $r.velho_exe -and (Hash-File $exe) -cne $r.velho_exe){Write-Atomic $exe ([IO.File]::ReadAllBytes($oldExe))}
        [IO.File]::Delete($ready)
    }
    Remove-Item -LiteralPath $swap -Recurse -Force -ErrorAction SilentlyContinue
}
function Swap-Version([string]$code,[string]$program,[long]$version){
    if([IO.Directory]::Exists($swap)){Remove-Item -LiteralPath $swap -Recurse -Force}
    [IO.Directory]::CreateDirectory($swap)|Out-Null
    try{
        $pairs=@(@($code,'novo.cs'),@($program,'novo.exe'),@($source,'velho.cs'));if([IO.File]::Exists($exe)){$pairs+=,@($exe,'velho.exe')};if([IO.File]::Exists($backup)){$pairs+=,@($backup,'guardado.cs')}
        foreach($pair in $pairs){Write-Safe (Join-Path $swap $pair[1]) ([IO.File]::ReadAllBytes($pair[0]))}
        $r=@{versao=$version;cs=(Hash-File $code);exe=(Hash-File $program);velho=(Hash-File $source);velho_exe=(Hash-File $exe);maior=(High-Text);guardado=(Hash-File $backup)}
        if((Hash-File (Join-Path $swap 'guardado.cs')) -cne $r.guardado){throw 'A copia da versao anterior guardada nao confere.'}
        Write-Atomic $ready (To-Bytes $r)
        Complete-Swap
    }catch{
        $why=$_.Exception.Message
        try{Undo-Swap}catch{Log ""A troca parou no meio e sera concluida na proxima abertura: $($_.Exception.Message)""}
        throw ""Troca dos arquivos falhou: $why""
    }
}
function Resume-Swap{
    if(![IO.Directory]::Exists($swap)){return}
    if(![IO.File]::Exists($ready)){Remove-Item -LiteralPath $swap -Recurse -Force -ErrorAction SilentlyContinue;return}
    try{Complete-Swap;Log 'A troca interrompida foi concluida.'}catch{
        Log ""A troca interrompida nao pode ser concluida: $($_.Exception.Message) Voltando a versao anterior.""
        Undo-Swap
    }
}

# ---- Consulta do canal. O manifesto e pequeno, e o pacote so e baixado quando ha versao nova.
function Update-FromChannel([string]$stage){
    $cfg=Read-Json $cfgPath
    if([string]$cfg.repo -cnotmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$'){throw 'Repositorio invalido.'}
    $current=Local-Version
    $base='https://raw.githubusercontent.com/'+$cfg.repo+'/updates/'
    $candidate=Join-Path $stage 'Candidate.cs';$program=Join-Path $stage 'Candidate.exe';$file=Join-Path $stage 'canal.json'
    Log 'Consultando canal oficial configurado...'
    $format=2
    if(Download ($base+'v2/manifesto.json') $file $MaxManifesto 30){$envelope=Read-Json $file}
    else{
        $format=1
        if(!(Download ($base+'update.json') $file $MaxCanal1 $PrazoPacote)){throw 'Canal sem publicacao.'}
        $envelope=Read-Json $file
    }
    $m=Open-Manifest $envelope $format
    $version=[long]$m.version
    if($version -le $current){Log ""Sem atualizacao nova (versao mais alta registrada: $current)."";return $false}
    $free=[long]::MaxValue;try{$free=(New-Object IO.DriveInfo([IO.Path]::GetPathRoot($root))).AvailableFreeSpace}catch{} # pasta de rede nao informa
    if($free -lt 7*[long]$m.size+$Folga){throw 'Espaco em disco insuficiente para atualizar com seguranca.'}
    if($format -eq 2){
        $zip=Join-Path $stage 'codigo.gz'
        if(!(Download ($base+'v2/codigo-'+$version+'.gz') $zip ([long]$m.gzip_size) $PrazoPacote)){throw 'Pacote ausente no canal.'}
        if((New-Object IO.FileInfo($zip)).Length -ne [long]$m.gzip_size -or (Hash-File $zip) -cne $m.gzip_sha256){throw 'Integridade do pacote invalida.'}
        Expand-Gzip $zip $candidate ([long]$m.size)
    }else{[IO.File]::WriteAllBytes($candidate,[Convert]::FromBase64String([string]$envelope.payload))}
    if((New-Object IO.FileInfo($candidate)).Length -ne [long]$m.size -or (Hash-File $candidate) -cne $m.sha256){throw 'Integridade do codigo invalida.'}
    Compile $candidate $program
    Test-Quiet $program
    Swap-Version $candidate $program $version
    Log ""Atualizacao $version instalada: assinatura, hash, compilacao e teste aprovados.""
    return $true
}

if($Verificar){
    # Usado antes de trocar o atualizador: prova que este arquivo carrega e acha o que precisa neste computador.
    try{
        $null=Find-Compiler
        if(![IO.File]::Exists($source)){throw 'Agent.cs nao encontrado.'}
        if([IO.File]::Exists($cfgPath)){$null=(Read-Json $cfgPath).repo}
        if([IO.File]::Exists($keyPath)){$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider;try{$rsa.PersistKeyInCsp=$false;$rsa.FromXmlString([IO.File]::ReadAllText($keyPath))}finally{$rsa.Dispose()}}
        $null=Local-Version
        $null=[IO.Compression.CompressionMode]::Decompress
        Write-Host 'BNB-Atualizador/2 pronto'
        exit 0
    }catch{Write-Host ""ERRO: $($_.Exception.Message)"";exit 1}
}

[IO.Directory]::CreateDirectory($state)|Out-Null
$mutex=New-Object Threading.Mutex($false,'Local\BNBIntelligenceUpdater')
$held=$false;$stage=$null
try{
    try{$held=$mutex.WaitOne(0)}catch [Threading.AbandonedMutexException]{$held=$true}
    if(!$held){throw 'Outra instancia do atualizador esta aberta.'}
    if(Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue){throw 'Feche o agente antes de atualizar ou restaurar.'}
    Resume-Swap
    if(![IO.File]::Exists($source)){throw 'Agent.cs nao encontrado.'}
    # Sobras de uma execucao interrompida: so o que este programa cria, com 32 digitos no nome.
    Get-ChildItem -LiteralPath $state -Directory|Where-Object{$_.Name -cmatch '^[0-9a-f]{32}$'}|Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    Get-ChildItem -LiteralPath $root,$state -File|Where-Object{$_.Name -cmatch '\.[0-9a-f]{32}\.tmp$'}|Remove-Item -Force -ErrorAction SilentlyContinue
    $stage=Join-Path $state ([guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($stage)|Out-Null
    $applied=$false
    if($Rollback){
        if(![IO.File]::Exists($backup)){throw 'Ainda nao ha versao anterior para restaurar.'}
        $program=Join-Path $stage 'Candidate.exe'
        Compile $backup $program
        Swap-Version $backup $program 0
        $applied=$true
        Log 'Versao anterior restaurada. A versao rejeitada nao sera reinstalada automaticamente.'
    }elseif($Teste){
    }elseif([IO.File]::Exists($cfgPath) -and [IO.File]::Exists($keyPath)){
        try{$applied=Update-FromChannel $stage}catch{Log ""Atualizacao recusada ou indisponivel: $($_.Exception.Message) Mantendo codigo local.""}
    }else{Log 'Canal ainda nao configurado; usando versao local.'}
    if(!$applied){
        $same=$false
        try{if([IO.File]::Exists($built)){$b=Read-Json $built;$same=$b.cs -ceq (Hash-File $source) -and $b.exe -ceq (Hash-File $exe)}}catch{}
        if(!$same){
            try{
                $local=Join-Path $stage 'Local.exe'
                Compile $source $local
                Write-Atomic $exe ([IO.File]::ReadAllBytes($local))
                Remember-Build
            }catch{
                if(![IO.File]::Exists($exe)){throw}
                Log 'Compilacao local falhou. Abrindo ultimo executavel existente.'
            }
        }
    }
    if($Teste){Start-Process -FilePath $exe -ArgumentList '--self-test'}else{Start-Process -FilePath $exe}
    exit 0
}catch{Log ""ERRO: $($_.Exception.Message)"";exit 1}
finally{
    if($stage -and [IO.Directory]::Exists($stage)){Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue}
    if($held){$mutex.ReleaseMutex()};$mutex.Dispose()
}
".Replace("\r","");
 }
}
