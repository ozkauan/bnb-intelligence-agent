param([switch]$Teste,[switch]$Rollback)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$root=$PSScriptRoot
$source=Join-Path $root 'Agent.cs'
$exe=Join-Path $root 'BNB-Intelligence-App.exe'
$state=Join-Path $root '.atualizador'
[IO.Directory]::CreateDirectory($state)|Out-Null
$log=Join-Path $state 'log.txt'
$utf8=New-Object Text.UTF8Encoding($false)
function Log($msg) { $line="$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $msg"; Write-Host $line; Add-Content -LiteralPath $log -Value $line -Encoding UTF8 }
function AtomicBytes($path,[byte[]]$bytes) {
    $tmp=$path+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
    try {
        [IO.File]::WriteAllBytes($tmp,$bytes)
        if([IO.File]::Exists($path)){[IO.File]::Replace($tmp,$path,[NullString]::Value)}else{[IO.File]::Move($tmp,$path)}
    } finally {if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Force}}
}
function Hash([byte[]]$bytes) { $sha=[Security.Cryptography.SHA256]::Create();try{([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()} }
function ReadLimited([string]$url,[int]$limit) {
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    $req=[Net.HttpWebRequest]::Create($url)
    $req.AllowAutoRedirect=$false; $req.Timeout=9000; $req.ReadWriteTimeout=9000; $req.UserAgent='BNB-Agent-Updater/1'
    $resp=$req.GetResponse()
    try {
        if($resp.ContentLength -gt $limit){throw 'Resposta grande demais.'}
        $stream=$resp.GetResponseStream(); $ms=New-Object IO.MemoryStream; $buffer=New-Object byte[] 8192
        try {while(($n=$stream.Read($buffer,0,$buffer.Length)) -gt 0){if($ms.Length+$n -gt $limit){throw 'Resposta grande demais.'};$ms.Write($buffer,0,$n)};return ,$ms.ToArray()}finally{$ms.Dispose();$stream.Dispose()}
    } finally {$resp.Dispose()}
}
function Compile([string]$src,[string]$out) {
    $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $csc=Join-Path $fx 'csc.exe'
    if(!(Test-Path -LiteralPath $csc)){throw 'Compilador .NET Framework x64 nao encontrado.'}
    $argsList=@('/nologo','/codepage:65001','/langversion:5','/target:winexe','/platform:x64','/optimize+',('/out:'+$out),'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
    foreach($ref in @('UIAutomationClient','UIAutomationTypes','WindowsBase')){$argsList+=('/r:'+(Join-Path $fx ("WPF\"+$ref+'.dll')))}
    $argsList+=$src
    & $csc @argsList
    if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $out)){throw 'Compilacao falhou.'}
}
function QuietTest($path) {
    $p=Start-Process -FilePath $path -ArgumentList '--self-test-quiet' -PassThru
    if(!$p.WaitForExit(20000)){try{$p.Kill()}catch{};throw 'Auto-teste excedeu 20 segundos.'}
    if($p.ExitCode -ne 0){throw 'Auto-teste falhou.'}
}
$mutex=New-Object Threading.Mutex($false,'Local\BNBIntelligenceUpdater')
$held=$false; $stage=$null
try {
    try{$held=$mutex.WaitOne(0)}catch [Threading.AbandonedMutexException]{$held=$true}
    if(!$held){throw 'Outra instancia do atualizador esta aberta.'}
    if(Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue){throw 'Feche o agente antes de atualizar ou restaurar.'}
    if(!(Test-Path -LiteralPath $source)){throw 'Agent.cs nao encontrado.'}
    $stage=Join-Path $state ([guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($stage)|Out-Null
    $candidate=Join-Path $stage 'Candidate.cs';$built=Join-Path $stage 'Candidate.exe'
    $backup=Join-Path $state 'anterior.cs';$high=Join-Path $state 'maior-versao.txt'
    $cfgPath=Join-Path $state 'canal.json';$keyPath=Join-Path $state 'publica.xml'
    $remoteApplied=$false
    if($Rollback) {
        if(!(Test-Path -LiteralPath $backup)){throw 'Ainda nao ha versao anterior para restaurar.'}
        Compile $backup $built
        AtomicBytes $source ([IO.File]::ReadAllBytes($backup))
        AtomicBytes $exe ([IO.File]::ReadAllBytes($built))
        Log 'Versao anterior restaurada. A versao rejeitada nao sera reinstalada automaticamente.'
    } elseif((Test-Path -LiteralPath $cfgPath) -and (Test-Path -LiteralPath $keyPath) -and !$Teste) {
        try {
            $cfg=Get-Content -LiteralPath $cfgPath -Raw|ConvertFrom-Json
            if($cfg.repo -cnotmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$'){throw 'Repositorio invalido.'}
            $localHigh=500L
            if(Test-Path -LiteralPath $high){$localHigh=[long]([IO.File]::ReadAllText($high))}
            $url='https://raw.githubusercontent.com/'+$cfg.repo+'/updates/update.json'
            Log 'Consultando canal oficial configurado...'
            $envlp=$utf8.GetString((ReadLimited $url 4194304))|ConvertFrom-Json
            [byte[]]$manifest=[Convert]::FromBase64String([string]$envlp.manifest)
            [byte[]]$sig=[Convert]::FromBase64String([string]$envlp.signature)
            if($manifest.Length -gt 4096 -or $sig.Length -gt 1024){throw 'Manifesto invalido.'}
            $rsa=New-Object Security.Cryptography.RSACryptoServiceProvider
            try{
                $rsa.PersistKeyInCsp=$false
                $rsa.FromXmlString([IO.File]::ReadAllText($keyPath))
                if(!$rsa.VerifyData($manifest,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'),$sig)){throw 'Assinatura digital INVALIDA.'}
            }finally{$rsa.Dispose()}
            $m=$utf8.GetString($manifest)|ConvertFrom-Json
            if($m.format -ne 1 -or $m.product -cne 'BNB-Intelligence-Agent' -or $m.mode -cne 'paper-only' -or ([string]$m.version) -cnotmatch '^[1-9][0-9]{0,8}$' -or $m.sha256 -cnotmatch '^[0-9a-f]{64}$'){throw 'Manifesto incompatível.'}
            $version=[long]$m.version
            if($version -gt $localHigh){
                [byte[]]$payload=[Convert]::FromBase64String([string]$envlp.payload)
                if($payload.Length -gt 2097152 -or $payload.Length -ne $m.size -or (Hash $payload) -cne $m.sha256){throw 'Integridade do codigo invalida.'}
                [IO.File]::WriteAllBytes($candidate,$payload)
                Compile $candidate $built
                QuietTest $built
                $old=[IO.File]::ReadAllBytes($source)
                AtomicBytes $backup $old
                $oldExe=$null
                if(Test-Path -LiteralPath $exe){$oldExe=[IO.File]::ReadAllBytes($exe)}
                try {
                    AtomicBytes $source $payload
                    AtomicBytes $exe ([IO.File]::ReadAllBytes($built))
                    AtomicBytes $high ($utf8.GetBytes([string]$version))
                }catch {
                    AtomicBytes $source $old
                    if($null -ne $oldExe){AtomicBytes $exe $oldExe}
                    throw
                }
                $remoteApplied=$true
                Log "Atualizacao $version instalada: assinatura, hash, compilacao e teste aprovados."
            }else{Log "Sem atualizacao nova (versao mais alta registrada: $localHigh)."}
        }catch{Log "Atualizacao recusada ou indisponivel: $($_.Exception.Message). Mantendo codigo local."}
    }elseif(!$Teste){Log 'Canal ainda nao configurado; usando versao local.'}
    if(!$remoteApplied -and !$Rollback) {
        try{
            $localBuild=Join-Path $stage 'Local.exe'
            Compile $source $localBuild
            AtomicBytes $exe ([IO.File]::ReadAllBytes($localBuild))
        }catch{
            if(!(Test-Path -LiteralPath $exe)){throw}
            Log 'Compilacao local falhou. Abrindo ultimo executavel existente.'
        }
    }
    if($Teste){Start-Process -FilePath $exe -ArgumentList '--self-test'}else{Start-Process -FilePath $exe}
    exit 0
}catch{Log "ERRO: $($_.Exception.Message)";exit 1}
finally{
    if($stage -and (Test-Path -LiteralPath $stage)){Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue}
    if($held){$mutex.ReleaseMutex()};$mutex.Dispose()
}
