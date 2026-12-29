# Testes do atualizador no Windows, com o PowerShell 5.1 e o compilador do .NET Framework de verdade.
# Pacotes ficticios, chave criada na hora e um servidor local no lugar de raw.githubusercontent.com. Nada e publicado.
# Muda o arquivo hosts e os certificados da maquina, por isso so roda em uma maquina descartavel do GitHub Actions.
param([string]$Grupo='antigo',[string]$Modo='cai',[string]$Real)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true'){throw 'So roda no GitHub Actions: muda o hosts e os certificados da maquina.'}
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$utf8=New-Object Text.UTF8Encoding($false)
$base=Join-Path $env:RUNNER_TEMP ('atualizador '+[char]0xE1+'rea '+$Grupo) # espaco e acento, como uma pasta de usuario
[IO.Directory]::CreateDirectory($base)|Out-Null
$novo=Join-Path $repo 'atualizador\Atualizador.ps1';$antigo=Join-Path $PSScriptRoot 'Atualizador-1.ps1'
$script:certos=0;$script:erros=0;$script:n=0

function Conferir([bool]$ok,[string]$texto){if($ok){$script:certos++}else{$script:erros++;Write-Host "  FALHA: $texto" -ForegroundColor Red}}
function Caso([string]$nome,[scriptblock]$corpo){
    $antes=$script:erros;$t=[Diagnostics.Stopwatch]::StartNew();$servidor.Zerar();$script:saida=''
    try{& $corpo}catch{$script:erros++;Write-Host "  FALHA: $($_.Exception.Message) $($_.ScriptStackTrace)" -ForegroundColor Red}
    if($script:erros -gt $antes){Write-Host "FALHA  $nome";Write-Host $script:saida}else{Write-Host "OK     $nome ($([int]$t.Elapsed.TotalSeconds) s)"}
}
function Hash([string]$p){if(Test-Path -LiteralPath $p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}else{''}}
function HashB([byte[]]$b){$s=[Security.Cryptography.SHA256]::Create();([BitConverter]::ToString($s.ComputeHash($b))).Replace('-','').ToLowerInvariant()}

# Programa ficticio: passa ou falha no autoteste e anota qual versao abriu.
function Programa([long]$v,[int]$tamanho=0,[string]$auto='return 0;',[string]$quebra='',[string]$marca='BNB-Atualizador/2'){
    $t="using System;using System.IO;`nnamespace Falso{static class P{const string BuildNumber=`"$v`";`n[STAThread]static int Main(string[] a){if(Array.IndexOf(a,`"--self-test-quiet`")>=0){$auto}File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,`"abriu.txt`"),BuildNumber+`"\n`");return 0;}}}$quebra`n// $marca`n"
    if($tamanho -gt 0){
        $sb=New-Object Text.StringBuilder($t,$tamanho);$linha='// '+('x'*96)+"`n"
        while($sb.Length+$linha.Length -le $tamanho){$null=$sb.Append($linha)}
        $falta=$tamanho-$sb.Length;if($falta -gt 0){$null=$sb.Append(' '*($falta-1)).Append("`n")}
        $t=$sb.ToString()
    }
    return ,$utf8.GetBytes($t)
}
function Instalar([long]$v,[string]$script=$novo){
    $script:n++;$p=Join-Path $base ("inst $Grupo "+$script:n);[IO.Directory]::CreateDirectory("$p\.atualizador")|Out-Null;[IO.Directory]::CreateDirectory("$p\dados")|Out-Null
    [IO.File]::WriteAllBytes("$p\Agent.cs",(Programa $v))
    Copy-Item -LiteralPath $script -Destination "$p\Atualizador.ps1"
    Copy-Item -LiteralPath "$repo\atualizador\novo-iniciar.cmd" -Destination "$p\iniciar.cmd"
    Copy-Item -LiteralPath "$repo\atualizador\Restaurar-versao.cmd" -Destination $p
    [IO.File]::WriteAllText("$p\.atualizador\canal.json",'{"repo":"teste/canal"}');[IO.File]::WriteAllText("$p\.atualizador\publica.xml",$publica)
    [IO.File]::WriteAllText("$p\.atualizador\maior-versao.txt",[string]$v)
    [IO.File]::WriteAllText("$p\dados\paper-ficticio.json",'{"Cash":295,"Positions":[{"Address":"0xficticio","Qty":2}],"Cohort":"V7.4-ficticia"}')
    return $p
}
function Rodar([string]$p,[string]$cmd='iniciar.cmd',[bool]$abre=$true){
    $abriu=(Abertas $p).Count
    # Pelo arquivo .cmd, como o usuario faz. A entrada vazia responde ao "pause".
    $pi=New-Object Diagnostics.ProcessStartInfo($env:ComSpec,"/c `"`"$p\$cmd`" <nul >`"$p\saida.txt`" 2>&1`"");$pi.UseShellExecute=$false;$pi.WorkingDirectory=$env:RUNNER_TEMP
    $q=[Diagnostics.Process]::Start($pi);if(!$q.WaitForExit(300000)){$q.Kill();throw 'atualizador nao terminou'}
    $script:codigo=$q.ExitCode;$script:saida=[IO.File]::ReadAllText("$p\saida.txt")
    if((($cmd -eq 'iniciar.cmd' -and $abre) -or $script:saida -match 'Versao anterior restaurada') -and $script:codigo -eq 0){$fim=(Get-Date).AddSeconds(15);while((Abertas $p).Count -le $abriu -and (Get-Date) -lt $fim){Start-Sleep -Milliseconds 100}}
    $fim=(Get-Date).AddSeconds(15);while((Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue) -and (Get-Date) -lt $fim){Start-Sleep -Milliseconds 100}
}
function Abertas([string]$p){if(Test-Path -LiteralPath "$p\abriu.txt"){return ,@([IO.File]::ReadAllLines("$p\abriu.txt"))}else{return ,@()}}
function Numero([string]$arquivo){if(!(Test-Path -LiteralPath $arquivo)){return 0};$m=[regex]::Match([IO.File]::ReadAllText($arquivo),'BuildNumber="([0-9]+)"');if($m.Success){[long]$m.Groups[1].Value}else{0}}
# O estado que o usuario ve: codigo, programa que abriu, versao mais alta, versao anterior guardada, e nada sobrando no meio.
function Estado([string]$p,[long]$v,[long]$maior,[long]$anterior=-1,[string]$nota=''){
    $a=Abertas $p;$u=if($a.Count){[long]$a[-1]}else{0}
    Conferir ((Numero "$p\Agent.cs") -eq $v) "$nota codigo $(Numero "$p\Agent.cs"), esperado $v"
    Conferir ($u -eq $v) "$nota abriu $u, esperado $v"
    Conferir ([IO.File]::ReadAllText("$p\.atualizador\maior-versao.txt") -eq [string]$maior) "$nota maior versao $([IO.File]::ReadAllText("$p\.atualizador\maior-versao.txt")), esperado $maior"
    if($anterior -ge 0){Conferir ((Numero "$p\.atualizador\anterior.cs") -eq $anterior) "$nota anterior $(Numero "$p\.atualizador\anterior.cs"), esperado $anterior"}
    Conferir ((Hash "$p\dados\paper-ficticio.json") -eq (HashB $utf8.GetBytes('{"Cash":295,"Positions":[{"Address":"0xficticio","Qty":2}],"Cohort":"V7.4-ficticia"}'))) "$nota dados do usuario mudaram"
    $sobra=@(Get-ChildItem -LiteralPath "$p\.atualizador" -Directory)+@(Get-ChildItem -LiteralPath $p,"$p\.atualizador" -File -Filter '*.tmp');Conferir ($sobra.Count -eq 0) "$nota sobrou $($sobra -join ', ')"
}
function Canal{$script:n++;$c=Join-Path $base ('canal '+$script:n);[IO.Directory]::CreateDirectory($c)|Out-Null;$servidor.Raiz=$c;return $c}
function Publicar([string]$c,[long]$v,[byte[]]$codigo){$f=Join-Path $base 'fonte.cs';[IO.File]::WriteAllBytes($f,$codigo);$env:SIGN_KEY=$privada;try{& "$repo\atualizador\empacotar.ps1" -Fonte $f -Versao $v -Canal $c|Out-Null}finally{$env:SIGN_KEY=$null}}
function Gzip([byte[]]$b){$ms=New-Object IO.MemoryStream;$g=New-Object IO.Compression.GZipStream($ms,[IO.Compression.CompressionLevel]::Optimal,$true);$g.Write($b,0,$b.Length);$g.Dispose();return ,$ms.ToArray()}
function Assinar([hashtable]$m,[string]$chave=$privada){
    $b=$utf8.GetBytes(($m|ConvertTo-Json -Compress));$r=New-Object Security.Cryptography.RSACryptoServiceProvider;$r.PersistKeyInCsp=$false;$r.FromXmlString($chave)
    try{@{manifest=[Convert]::ToBase64String($b);signature=[Convert]::ToBase64String($r.SignData($b,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256')))}}finally{$r.Dispose()}
}
# Escreve direto no canal, sem as travas de empacotar.ps1: e o que um canal adulterado ou uma publicacao errada teriam.
function Forjar([string]$c,[long]$v,[byte[]]$codigo,[hashtable]$muda=@{},[string]$chave=$privada,[byte[]]$pacote=$null){
    if($null -eq $pacote){$pacote=Gzip $codigo}
    $m=@{format=2;product='BNB-Intelligence-Agent';mode='paper-only';version=$v;sha256=(HashB $codigo);size=$codigo.Length;gzip_sha256=(HashB $pacote);gzip_size=$pacote.Length}
    foreach($k in $muda.Keys){if($null -eq $muda[$k]){$m.Remove($k)}else{$m[$k]=$muda[$k]}}
    [IO.Directory]::CreateDirectory("$c\v2")|Out-Null;[IO.File]::WriteAllBytes("$c\v2\codigo-$v.gz",$pacote);[IO.File]::WriteAllText("$c\v2\manifesto.json",((Assinar $m $chave)|ConvertTo-Json -Compress),$utf8)
}
function Forjar1([string]$c,[long]$v,[byte[]]$codigo,[hashtable]$muda=@{}){
    $m=@{format=1;product='BNB-Intelligence-Agent';mode='paper-only';version=$v;sha256=(HashB $codigo);size=$codigo.Length};foreach($k in $muda.Keys){$m[$k]=$muda[$k]}
    $e=Assinar $m;$e.payload=[Convert]::ToBase64String($codigo);[IO.File]::WriteAllText("$c\update.json",($e|ConvertTo-Json -Compress),$utf8)
}
function Recusa([string]$nome,[string]$script,[scriptblock]$canal,[string]$motivo){
    Caso $nome {$p=Instalar 600 $script;$c=Canal;& $canal $c;$antes=Hash "$p\Agent.cs";Rodar $p;Estado $p 600 600;Conferir ((Hash "$p\Agent.cs") -eq $antes) 'codigo mudou';Conferir (!(Test-Path -LiteralPath "$p\.atualizador\anterior.cs")) 'gravou versao anterior';Conferir ($script:saida -match $motivo) "motivo esperado: $motivo"}
}
# Copia do atualizador que cai ou falha na escrita de numero $k, para testar a interrupcao em cada ponto da troca.
# $quando troca a escrita $k por outra condicao. Em flagra.cs fica o anterior.cs do momento da falha: prova se ele ja tinha sido trocado.
function Sabotar([string]$p,[int]$k,[string]$modo,[string]$quando="`$global:conta -eq $k"){
    $cai='Stop-Process -Id $PID -Force;Start-Sleep 9';$erro="throw 'Espaco insuficiente (simulado)'"
    $t=[IO.File]::ReadAllText($novo);$acao=switch($modo){'cai'{$cai}'meio'{"[IO.File]::WriteAllBytes(`$path,[byte[]]`$bytes[0..([int](`$bytes.Length/2))]);$cai"}'falha'{$erro}'desfaz'{"`$global:queda=`$global:conta+$k;$erro"}}
    $a="`$global:conta++;if($quando){if([IO.File]::Exists(`$backup)){[IO.File]::Copy(`$backup,(Join-Path `$state 'flagra.cs'),`$true)};[IO.File]::WriteAllText((Join-Path `$state 'sabotado.txt'),`$path);$acao}`n"
    if($modo -eq 'desfaz'){$a+="if(`$global:conta -eq `$global:queda){[IO.File]::WriteAllText((Join-Path `$state 'desfazendo.txt'),`$path);$cai}`n"}
    $velho='function Write-Safe([string]$path,[byte[]]$bytes){'+"`n";if($t.IndexOf($velho) -lt 0){throw 'atualizador mudou, ajuste a sabotagem'}
    $t=$t.Replace($velho,$velho+$a)
    $velho="else{[IO.File]::Move(`$tmp,`$path)}`n";if($t.IndexOf($velho) -lt 0){throw 'atualizador mudou, ajuste a sabotagem'}
    if($modo -ne 'meio'){$t=$t.Replace($velho,$velho+$a)}
    [IO.File]::WriteAllText("$p\Atualizador.ps1",$t,$utf8)
}
# A 600 guardada e a 601 em uso, pronta para receber a 602.
function Preparar([string]$c,[string]$nota=''){
    $p=Instalar 600;$servidor.Raiz=$c;Publicar $c 601 (Programa 601);Rodar $p;Estado $p 601 601 600 "preparo $nota"
    $script:exe601=Hash "$p\BNB-Intelligence-App.exe";Publicar $c 602 (Programa 602);return $p
}
# Logo depois da falha, antes de qualquer tentativa nova: a 601 inteira, a 600 ainda guardada, e a volta a 600 sem rede funcionando.
function Preservada([string]$p,[string]$nota,[bool]$mesmoExe=$true){
    Estado $p 601 601 600 "$nota, logo depois"
    Conferir ((Hash "$p\Agent.cs") -eq (HashB (Programa 601))) "$nota codigo da 601 mudou"
    if($mesmoExe){Conferir ((Hash "$p\BNB-Intelligence-App.exe") -eq $script:exe601) "$nota executavel da 601 mudou"}
    Conferir ((Hash "$p\.atualizador\anterior.cs") -eq (HashB (Programa 600))) "$nota a 600 guardada se perdeu"
    $q="$p volta";Copy-Item -LiteralPath $p -Destination $q -Recurse;Copy-Item -LiteralPath $novo -Destination "$q\Atualizador.ps1" -Force
    $antes=$servidor.Raiz;$servidor.Raiz=Join-Path $base 'nada';$servidor.Zerar();Rodar $q 'Restaurar-versao.cmd';$servidor.Raiz=$antes
    Estado $q 600 601 600 "$nota, restaurada sem rede";Conferir (@($servidor.Vistos()).Count -eq 0) "$nota usou a rede para restaurar"
}

# ---- Preparo da maquina
$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider(3072);$rsa.PersistKeyInCsp=$false;$privada=$rsa.ToXmlString($true);$publica=$rsa.ToXmlString($false);$rsa.Dispose()
$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider(3072);$rsa.PersistKeyInCsp=$false;$outra=$rsa.ToXmlString($true);$rsa.Dispose()
Add-Type -Path (Join-Path $PSScriptRoot 'Servidor.cs') -ReferencedAssemblies System.dll,System.Core.dll
$cert=New-SelfSignedCertificate -DnsName 'raw.githubusercontent.com' -CertStoreLocation Cert:\LocalMachine\My -NotAfter (Get-Date).AddDays(2)
$loja=New-Object Security.Cryptography.X509Certificates.X509Store('Root','LocalMachine');$loja.Open('ReadWrite');$loja.Add($cert)
$hosts="$env:WINDIR\System32\drivers\etc\hosts";$hostsAntes=[IO.File]::ReadAllText($hosts);[IO.File]::WriteAllText($hosts,$hostsAntes.TrimEnd()+"`r`n127.0.0.1 raw.githubusercontent.com`r`n")
$servidor=New-Object ServidorFalso($cert,$base)
try{
    Conferir ([Net.Dns]::GetHostAddresses('raw.githubusercontent.com')[0].ToString() -eq '127.0.0.1') 'o endereco do canal deveria ser local';if($erros){throw 'ambiente nao isolado'}
    Write-Host "PowerShell $($PSVersionTable.PSVersion), $([Environment]::OSVersion.VersionString), grupo $Grupo"
    . (Join-Path $PSScriptRoot "Grupo-$Grupo.ps1")
}finally{
    $servidor.Dispose();[IO.File]::WriteAllText($hosts,$hostsAntes);$loja.Remove($cert);$loja.Close();Remove-Item "Cert:\LocalMachine\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
}
Write-Host "$certos verificacoes, $erros falhas"
if($erros){exit 1}
