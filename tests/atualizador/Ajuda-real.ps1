# Usado pelos grupos que abrem o programa de verdade: Grupo-real, Grupo-p1 e Grupo-publicada.
$dados=Join-Path $env:LOCALAPPDATA 'BNBIntelligenceAgentV2'
if(Test-Path -LiteralPath $dados){throw 'Ja existe uma pasta de dados aqui'}
function Ler-Estado([int]$v,[string]$pasta,[int]$s=6,[string]$o=''){$r=& "$m\passo$v.exe" $pasta $s $o|Out-String;$h=@{};if($r -notmatch 'ESTADO (.*)'){throw "passo sem estado: $r"};foreach($x in $Matches[1].Trim() -split ' '){$k,$w=$x -split '=',2;$h[$k]=$w};Write-Host "    $($Matches[1].Trim())";return $h}
function Copiar([string]$de){$para=Join-Path $base ('copia '+[guid]::NewGuid().ToString('N').Substring(0,6));Copy-Item -LiteralPath $de -Destination $para -Recurse;return $para}
# Tudo o que o historico e as carteiras tinham continua la: os arquivos do historico permanente so crescem.
function Historico([string]$pasta){$h=@{};Get-ChildItem -LiteralPath "$pasta\historico" -Recurse -File|Where-Object{$_.Extension -in '.ndjson','.jsonl','.gz'}|ForEach-Object{$h[$_.FullName.Substring($pasta.Length)]=[IO.File]::ReadAllBytes($_.FullName)};return $h}
function Continua($antes,[string]$pasta){foreach($k in $antes.Keys){$a=$antes[$k];$f=$pasta+$k;if(!(Test-Path -LiteralPath $f)){return "sumiu $k"};$b=[IO.File]::ReadAllBytes($f);if($b.Length -lt $a.Length){return "encolheu $k"};$c=New-Object byte[] $a.Length;[Array]::Copy($b,$c,$a.Length);if((HashB $c) -ne (HashB $a)){return "mudou $k"}};return ''}
# Abre pelo iniciar.cmd e fecha pelo X. Devolve quanto tempo levou ate a janela.
function Abrir([string]$p,[string]$antes='',[string]$cmd='iniciar.cmd'){
    $t=[Diagnostics.Stopwatch]::StartNew();$pi=New-Object Diagnostics.ProcessStartInfo($env:ComSpec,"/c `"`"$p\$cmd`" <nul >`"$p\saida.txt`" 2>&1`"");$pi.UseShellExecute=$false
    $q=[Diagnostics.Process]::Start($pi);if(!$q.WaitForExit(400000)){throw 'nao terminou'};$script:saida=[IO.File]::ReadAllText("$p\saida.txt");Write-Host "    $([int]$t.Elapsed.TotalSeconds) s: $(($script:saida -split "`n")|Where-Object{$_ -match '^20'}|Select-Object -Last 1)"
    if($cmd -eq 'Restaurar-atualizador.cmd'){return} # os outros abrem o programa no fim
    $fim=(Get-Date).AddSeconds(60);do{Start-Sleep -Milliseconds 300;$app=Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue}while((!$app -or $app.MainWindowHandle -eq 0) -and (Get-Date) -lt $fim)
    Conferir ($null -ne $app -and $app.MainWindowHandle -ne 0) 'a janela nao abriu';if(!$app){return}
    Start-Sleep -Seconds 6;if($antes){& ([scriptblock]::Create($antes))}
    $null=$app.CloseMainWindow();if(!$app.WaitForExit(30000)){$app.Kill();Conferir $false 'a janela nao fechou'}
}
