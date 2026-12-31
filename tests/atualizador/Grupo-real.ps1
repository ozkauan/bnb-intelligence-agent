# O codigo de verdade: 526 e 527 publicadas, o atualizador antigo, a versao deste PR como transicao e o atualizador novo acima de 2 MiB.
# Os dados sao ficticios. O programa abre a janela, com a rede cortada pelo firewall, e e fechado como o usuario faz.
. (Join-Path $PSScriptRoot 'Codigo.ps1')
$dados=Join-Path $env:LOCALAPPDATA 'BNBIntelligenceAgentV2'
if(Test-Path -LiteralPath $dados){throw 'Ja existe uma pasta de dados aqui'}
$velhas=@{526='c0e001a';527='09ec19d'}
$m=Join-Path $base 'versoes';[IO.Directory]::CreateDirectory($m)|Out-Null
foreach($v in 526,527){git -C $repo worktree add --quiet --detach "$m\w$v" $velhas[$v];if($LASTEXITCODE -ne 0){throw 'git'};Juntar "$m\w$v" "$m\$v.cs"}
Juntar $repo "$m\900.cs" 900;Multiplicar "$m\900.cs" "$m\901.cs" 2;[IO.File]::WriteAllText("$m\901.cs",[IO.File]::ReadAllText("$m\901.cs",$utf8).Replace('BuildNumber="900"','BuildNumber="901"'),$utf8)
Write-Host "526: $((Get-Item "$m\526.cs").Length) bytes, 527: $((Get-Item "$m\527.cs").Length), esta versao: $((Get-Item "$m\900.cs").Length), versao grande: $((Get-Item "$m\901.cs").Length)"
foreach($v in 526,527){Csc "$m\passo$v.exe" 'Passo' @("$m\$v.cs","$m\w$v\tests\*.cs","$PSScriptRoot\Passo.cs")}
Csc "$m\passo900.exe" 'Passo' @("$m\900.cs","$repo\tests\*.cs","$PSScriptRoot\Passo.cs");Csc "$m\testes.exe" 'Resistencia' @("$m\900.cs","$repo\tests\*.cs")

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
foreach($v in 526,527){Caso "build $v, atualizador antigo, transicao, troca do atualizador, codigo de 4 MB e volta" {
    $p=Instalar $v $antigo;Copy-Item "$m\$v.cs" "$p\Agent.cs" -Force;foreach($d in 'Inbound','Outbound'){$null=New-NetFirewallRule -DisplayName "teste $v $d" -Direction $d -Program "$p\BNB-Intelligence-App.exe" -Action Block}
    if(Test-Path -LiteralPath $dados){Remove-Item -LiteralPath $dados -Recurse -Force} # pasta criada por este proprio teste, em uma maquina descartavel
    $s0=Ler-Estado $v $dados 9 'compra gb5';python -I "$PSScriptRoot\envelhecer.py" $dados 40;if($LASTEXITCODE -ne 0){throw 'envelhecer'};$h0=Historico $dados;Conferir ($h0.Count -gt 0) 'sem historico permanente'
    $igual={param($s,$nota) foreach($k in 'motor','caixa','posicoes','operacoes','coorte','gb','cota'){Conferir ($s[$k] -eq $s0[$k]) "$nota $k`: $($s[$k]), era $($s0[$k])"};$r=Continua $h0 $dados;Conferir ($r -eq '') "$nota historico $r"}
    $c=Canal;Publicar $c 900 ([IO.File]::ReadAllBytes("$m\900.cs"))
    # Uma copia mostra o que a versao nova leria logo depois da antiga, sem gastar a passagem.
    $s=Ler-Estado 900 (Copiar $dados);& $igual $s 'leitura direta';Conferir ([double]$s.trecho -ge 40 -and $s.veredito -eq 'Compatible') "estabilidade seguida: $($s.trecho) h, $($s.veredito)"
    Abrir $p "`$r=& `"`$m\testes.exe`" --trocar-atualizador `"$p`";Conferir (`$LASTEXITCODE -eq 0) `"troca: `$r`""
    Conferir ((Numero "$p\Agent.cs") -eq 900 -and [IO.File]::ReadAllText("$p\.atualizador\maior-versao.txt") -eq '900') "nao chegou a transicao: $($script:saida)";Conferir ((Hash "$p\Atualizador.ps1") -eq (Hash $novo)) 'atualizador nao trocado'
    $s=Ler-Estado 900 (Copiar $dados);& $igual $s 'na transicao';$e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir ([double]$e.Cohorts[0].ValidSeconds -ge 144000) "observacao acumulada: $($e.Cohorts[0].ValidSeconds) s"
    Publicar $c 901 ([IO.File]::ReadAllBytes("$m\901.cs"));Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 901 -and (Numero "$p\.atualizador\anterior.cs") -eq 900) "nao chegou a versao grande: $($script:saida)";$s=Ler-Estado 900 (Copiar $dados);& $igual $s 'na versao grande'
    Abrir $p '' 'Restaurar-versao.cmd';Conferir ((Numero "$p\Agent.cs") -eq 900) 'nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 900) 'reinstalou a rejeitada';$s=Ler-Estado 900 (Copiar $dados);& $igual $s 'depois da volta'
    # O atualizador antigo de volta, com o programa novo: nada baixa de novo e o programa abre.
    Abrir $p '' 'Restaurar-atualizador.cmd';Conferir ((Hash "$p\Atualizador.ps1") -eq (Hash $antigo)) 'atualizador nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 900 -and $script:saida -match 'Sem atualizacao nova') 'o antigo mudou a versao'
}}
