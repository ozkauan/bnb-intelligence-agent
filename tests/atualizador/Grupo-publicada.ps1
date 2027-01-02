# Das versoes publicadas, a 529 (commit 1551b71) e a 528 de transicao (6e894f9), para a deste PR, com os numeros de verdade: atualizar, usar, voltar e atualizar de novo.
# Dados ficticios, com parametro do agente alterado, posicao aberta, limite de 5 GB e 40 horas de observacao. O programa abre com a rede cortada.
. (Join-Path $PSScriptRoot 'Codigo.ps1')
. (Join-Path $PSScriptRoot 'Ajuda-real.ps1')
$m=Join-Path $base 'versoes';[IO.Directory]::CreateDirectory($m)|Out-Null;$nova=[int]([IO.File]::ReadAllText("$repo\release-version.txt").Trim())
Juntar $repo "$m\$nova.cs";if((Numero "$m\$nova.cs") -ne $nova){throw "numero: $(Numero "$m\$nova.cs"), release-version $nova"}
Csc "$m\passo$nova.exe" 'Passo' @("$m\$nova.cs","$repo\tests\*.cs","$PSScriptRoot\Passo.cs")
$publicadas=@(@(528,'6e894f9'),@(529,'1551b71'))
foreach($x in $publicadas){
    $velha=$x[0];git -C $repo worktree add --quiet --detach "$m\w$velha" $x[1];if($LASTEXITCODE -ne 0){throw 'git'}
    Juntar "$m\w$velha" "$m\$velha.cs";if((Numero "$m\$velha.cs") -ne $velha -or $nova -le $velha){throw "numeros: $(Numero "$m\$velha.cs") e $nova"}
    Write-Host "$velha`: $((Get-Item "$m\$velha.cs").Length) bytes, $nova`: $((Get-Item "$m\$nova.cs").Length)"
    Csc "$m\passo$velha.exe" 'Passo' @("$m\$velha.cs","$m\w$velha\tests\*.cs","$PSScriptRoot\Passo.cs")
}
# A base de aprendizado tambem so cresce.
function Aprendizado([string]$pasta){$h=@{};Get-ChildItem -LiteralPath "$pasta\estudos-cadeia\dados" -Recurse -File|Where-Object{$_.Extension -in '.jsonl','.gz'}|ForEach-Object{$h[$_.FullName.Substring($pasta.Length)]=[IO.File]::ReadAllBytes($_.FullName)};return $h}
# Cada preferencia que a versao antiga gravou continua igual na nova.
function Preferencias($a,[string]$pasta){$b=[IO.File]::ReadAllText("$pasta\interface-v1.json")|ConvertFrom-Json;foreach($k in $a.PSObject.Properties){if(($k.Value|ConvertTo-Json -Compress -Depth 9) -ne ($b.($k.Name)|ConvertTo-Json -Compress -Depth 9)){return "$($k.Name): $($b.($k.Name)|ConvertTo-Json -Compress -Depth 9)"}};return ''}

foreach($velha in @($publicadas|ForEach-Object{$_[0]})){
Caso "$velha publicada, $nova, volta e $nova de novo, com os mesmos dados" {
    if(Test-Path -LiteralPath $dados){Remove-Item -LiteralPath $dados -Recurse -Force} # cada partida tem os seus dados ficticios
    $p=Instalar $velha;Copy-Item "$m\$velha.cs" "$p\Agent.cs" -Force;foreach($d in 'Inbound','Outbound'){$null=New-NetFirewallRule -DisplayName "teste publicada $d" -Direction $d -Program "$p\BNB-Intelligence-App.exe" -Action Block}
    $s0=Ler-Estado $velha $dados 9 'compra gb5 param';python -I "$PSScriptRoot\envelhecer.py" $dados 40;if($LASTEXITCODE -ne 0){throw 'envelhecer'}
    $h0=Historico $dados;$a0=Aprendizado $dados;$u0=[IO.File]::ReadAllText("$dados\interface-v1.json")|ConvertFrom-Json;Conferir ($h0.Count -gt 0 -and $a0.Count -gt 0) "sem historico ($($h0.Count)) ou sem base de aprendizado ($($a0.Count))";Conferir ($s0.posicoes -ne '' -and $s0.gb -eq '5') 'dados de partida'
    $igual={param($s,$nota,$pasta=$dados) foreach($k in 'motor','caixa','posicoes','operacoes','gb','cota'){Conferir ($s[$k] -eq $s0[$k]) "$nota $k`: $($s[$k]), era $($s0[$k])"};foreach($r in (Continua $h0 $pasta),(Continua $a0 $pasta),(Preferencias $u0 $pasta)){Conferir ($r -eq '') "$nota, $r"}}
    # Leitura direta, logo depois da antiga: a coorte e as 72 horas seguidas continuam.
    $x=Copiar $dados;$s=Ler-Estado $nova $x;& $igual $s 'leitura direta' $x;Conferir ($s.coorte -eq $s0.coorte -and $s.veredito -eq 'Compatible' -and $s.integra -eq 'sim' -and [double]$s.trecho -ge 40) "coorte $($s.coorte), era $($s0.coorte), $($s.veredito), integra $($s.integra), trecho $($s.trecho)"
    $c=Canal;foreach($v in @($publicadas|ForEach-Object{$_[0]}|Where-Object{$_ -le $velha})){Publicar $c $v ([IO.File]::ReadAllBytes("$m\$v.cs"))};Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq $velha) 'a publicada nao abriu'
    $u0=[IO.File]::ReadAllText("$dados\interface-v1.json")|ConvertFrom-Json;$antigo1=Hash "$c\update.json"
    Publicar $c $nova ([IO.File]::ReadAllBytes("$m\$nova.cs"));Conferir ((Hash "$c\update.json") -eq $antigo1 -and (Test-Path -LiteralPath "$c\v2\codigo-$nova.gz")) 'o canal antigo mudou, ou o novo nao recebeu'
    Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq $nova -and (Numero "$p\.atualizador\anterior.cs") -eq $velha) "nao chegou a $nova`: $($script:saida)"
    $x=Copiar $dados;$s=Ler-Estado $nova $x;& $igual $s "na $nova" $x;Conferir ($s.coorte -eq $s0.coorte -and $s.integra -eq 'sim') "na $nova`: coorte $($s.coorte), era $($s0.coorte), integra $($s.integra)"
    $e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir ([double]$e.Cohorts[0].ValidSeconds -ge 144000) "observacao acumulada: $($e.Cohorts[0].ValidSeconds) s"
    # Uma venda na nova continua na volta para a publicada e na atualizacao seguinte, sem perder nem repetir.
    $v=Ler-Estado $nova $x 6 'venda';Conferir ([int]$v.operacoes -eq [int]$s0.operacoes+1 -and $v.posicoes -eq '') "a $nova nao vendeu: $($v.operacoes)"
    foreach($n in $velha,$nova){$s=Ler-Estado $n $x;foreach($k in 'motor','caixa','posicoes','operacoes','gb','cota'){Conferir ($s[$k] -eq $v[$k]) "venda feita na $nova, lida pela $n, $k`: $($s[$k]), era $($v[$k])"}}
    # Volta pelo arquivo do usuario, sem reinstalar a rejeitada.
    Abrir $p '' 'Restaurar-versao.cmd';Conferir ((Numero "$p\Agent.cs") -eq $velha) 'nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq $velha) "reinstalou a $nova";$x=Copiar $dados;$s=Ler-Estado $velha $x;& $igual $s 'depois da volta' $x
    $e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir (@($e.Cohorts|Where-Object{[double]$_.ValidSeconds -ge 144000}).Count -ge 1) 'a observacao acumulada sumiu na volta'
}
}
$velha=528
Caso "$velha com o atualizador antigo continua na $velha" {
    $p=Instalar $velha $antigo;Copy-Item "$m\$velha.cs" "$p\Agent.cs" -Force;$c=Canal;Publicar $c $velha ([IO.File]::ReadAllBytes("$m\$velha.cs"));Publicar $c $nova ([IO.File]::ReadAllBytes("$m\$nova.cs"))
    $null=New-NetFirewallRule -DisplayName 'teste publicada antigo' -Direction Outbound -Program "$p\BNB-Intelligence-App.exe" -Action Block
    Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq $velha -and $script:saida -match 'Sem atualizacao nova') "o atualizador antigo mudou a versao: $($script:saida)"
}
