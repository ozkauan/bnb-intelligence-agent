# A rodada P1 pelo caminho de verdade: 527 publicada, a transicao do PR 37, o atualizador novo e so entao o codigo da P1, que ja passa de 2 MiB.
# Dados ficticios, com limite de 5 GB e todos os estudos ligados na P1. O programa abre com a rede cortada.
. (Join-Path $PSScriptRoot 'Codigo.ps1')
. (Join-Path $PSScriptRoot 'Ajuda-real.ps1')
$m=Join-Path $base 'versoes';[IO.Directory]::CreateDirectory($m)|Out-Null
foreach($v in @(@(527,'09ec19d',0),@(900,'aae37fc',900))){git -C $repo worktree add --quiet --detach "$m\w$($v[0])" $v[1];if($LASTEXITCODE -ne 0){throw 'git'};Juntar "$m\w$($v[0])" "$m\$($v[0]).cs" $v[2]}
Juntar $repo "$m\901.cs" 901
$tamanho=(Get-Item "$m\901.cs").Length;$pacote=(Gzip ([IO.File]::ReadAllBytes("$m\901.cs"))).Length
Write-Host "527: $((Get-Item "$m\527.cs").Length) bytes, transicao: $((Get-Item "$m\900.cs").Length), P1: $tamanho, pacote da P1: $pacote"
Csc "$m\passo527.exe" 'Passo' @("$m\527.cs","$m\w527\tests\*.cs","$PSScriptRoot\Passo.cs");Csc "$m\passo900.exe" 'Passo' @("$m\900.cs","$m\w900\tests\*.cs","$PSScriptRoot\Passo.cs");Csc "$m\passo901.exe" 'Passo' @("$m\901.cs","$repo\tests\*.cs","$PSScriptRoot\Passo.cs")
Csc "$m\testes.exe" 'Resistencia' @("$m\900.cs","$m\w900\tests\*.cs")

Caso 'tamanhos: a transicao cabe no canal antigo e a P1 so no novo' {
    Conferir ((Get-Item "$m\900.cs").Length -le 2097152) 'a transicao nao cabe no canal antigo';Conferir ($tamanho -gt 2097152 -and $tamanho -le 16777216) "codigo da P1: $tamanho";Conferir ($pacote -le 6291456) "pacote da P1: $pacote"
    $c2=Canal;Publicar $c2 527 ([IO.File]::ReadAllBytes("$m\527.cs"));$antes=Hash "$c2\update.json";$v2=Hash "$c2\v2\manifesto.json";$recusou=$false
    try{Publicar $c2 901 ([IO.File]::ReadAllBytes("$m\901.cs"))}catch{$recusou=$_.Exception.Message -match 'Publique antes uma versao de transicao'}
    Conferir $recusou 'a P1 foi empacotada antes da transicao';Conferir ((Hash "$c2\update.json") -eq $antes -and (Hash "$c2\v2\manifesto.json") -eq $v2 -and !(Test-Path -LiteralPath "$c2\v2\codigo-901.gz")) 'a recusa mudou o canal'
}
Caso '527, transicao, P1 com todos os estudos e volta' {
    $p=Instalar 527 $antigo;Copy-Item "$m\527.cs" "$p\Agent.cs" -Force;foreach($d in 'Inbound','Outbound'){$null=New-NetFirewallRule -DisplayName "teste p1 $d" -Direction $d -Program "$p\BNB-Intelligence-App.exe" -Action Block}
    $s0=Ler-Estado 527 $dados 9 'compra gb5';python -I "$PSScriptRoot\envelhecer.py" $dados 40;if($LASTEXITCODE -ne 0){throw 'envelhecer'};$h0=Historico $dados;Conferir ($h0.Count -gt 0) 'sem historico permanente'
    $igual={param($s,$nota) foreach($k in 'motor','caixa','posicoes','operacoes','coorte','gb','cota'){Conferir ($s[$k] -eq $s0[$k]) "$nota $k`: $($s[$k]), era $($s0[$k])"};$r=Continua $h0 $dados;Conferir ($r -eq '') "$nota historico $r"}
    $c=Canal;Publicar $c 900 ([IO.File]::ReadAllBytes("$m\900.cs"))
    # Leitura direta pela P1, sem passar pela transicao: prova so os dados, porque este caminho nao existe na instalacao.
    $s=Ler-Estado 901 (Copiar $dados);& $igual $s 'P1 le a 527';Conferir ($s.integra -eq 'sim') 'a carteira antiga abriu bloqueada';Conferir ([double]$s.trecho -ge 40 -and $s.veredito -eq 'Compatible') "estabilidade seguida: $($s.trecho) h, $($s.veredito)"
    # A P1 ja esta no canal novo, mas o atualizador antigo so enxerga a transicao.
    Publicar $c 901 ([IO.File]::ReadAllBytes("$m\901.cs"))
    Abrir $p "`$r=& `"`$m\testes.exe`" --trocar-atualizador `"$p`";Conferir (`$LASTEXITCODE -eq 0) `"troca: `$r`""
    Conferir ((Numero "$p\Agent.cs") -eq 900 -and (Hash "$p\Atualizador.ps1") -eq (Hash $novo)) "nao chegou a transicao com o atualizador novo: $($script:saida)";$s=Ler-Estado 900 (Copiar $dados);& $igual $s 'na transicao'
    Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 901 -and (Numero "$p\.atualizador\anterior.cs") -eq 900) "nao chegou a P1: $($script:saida)"
    $s=Ler-Estado 901 (Copiar $dados);& $igual $s 'na P1';$e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir ([double]$e.Cohorts[0].ValidSeconds -ge 144000) "observacao acumulada: $($e.Cohorts[0].ValidSeconds) s"
    # Todos os estudos ligados, com fontes que falham, e uma queda sem fechar.
    $s=Ler-Estado 901 $dados 9 'estudos';& $igual $s 'P1 com estudos';foreach($x in 'descoberta','execucao','redes','operacoes','forense','modelos'){Conferir (($s.pastas -split '\+') -contains $x) "sem a pasta $x`: $($s.pastas)"}
    $s=Ler-Estado 901 $dados 6 'estudos morto';& $igual $s 'antes da queda';$s=Ler-Estado 901 $dados 6;& $igual $s 'depois da queda'
    # P1.1: o diario financeiro nasce com a carteira, e as opcoes do motor abrem coorte propria. As versoes antigas ignoram os dois, e a volta nao perde nem repete operacao.
    $x=Copiar $dados;$diario=@(Get-ChildItem -LiteralPath $x -Filter '*.json.diario');Conferir ($diario.Count -ge 1) 'sem diario financeiro'
    $m1=Ler-Estado 901 $x 6 'motor';foreach($k in 'motor','caixa','posicoes','operacoes','gb','cota'){Conferir ($m1[$k] -eq $s0[$k]) "opcoes do motor, $k`: $($m1[$k]), era $($s0[$k])"};Conferir ($m1.coorte -ne $s0.coorte -and $m1.integra -eq 'sim') "as opcoes ligadas nao abriram outra coorte: $($m1.coorte)"
    $s=Ler-Estado 901 $x;Conferir ($s.coorte -eq $m1.coorte -and $s.veredito -eq 'Same') "as opcoes nao continuaram ligadas: $($s.coorte), $($s.veredito)"
    $h1=@{};foreach($f in $diario){$h1[$f.Name]=Hash $f.FullName};$s=Ler-Estado 900 $x;& $igual $s 'transicao ignora as opcoes do motor';foreach($f in $diario){Conferir ((Hash $f.FullName) -eq $h1[$f.Name]) "a transicao mexeu no diario $($f.Name)"}
    $v=Ler-Estado 527 $x 6 'venda';Conferir ([int]$v.operacoes -eq [int]$s0.operacoes+1 -and $v.posicoes -eq '') "a 527 nao vendeu: $($v.operacoes)"
    foreach($volta in 1,2){$s=Ler-Estado 901 $x;foreach($k in 'caixa','posicoes','operacoes','gb','cota'){Conferir ($s[$k] -eq $v[$k]) "abertura $volta depois da venda na 527, $k`: $($s[$k]), era $($v[$k])"};Conferir ($s.integra -eq 'sim' -and $s.coorte -eq $m1.coorte) "abertura $volta`: integra $($s.integra), coorte $($s.coorte)"}
    # Controle: a carteira antiga no lugar da atual e sem diario. So o historico permanente sabe da venda, e as entradas esperam a pessoa.
    Remove-Item (Join-Path $x '*.diario');$velha=@(Get-ChildItem -LiteralPath $dados -Filter 'paper*.json'|Where-Object{(Get-Content -Raw -LiteralPath $_.FullName) -match '"History":\[\{'});Conferir ($velha.Count -ge 1) 'sem carteira com operacoes';foreach($f in $velha){Copy-Item -LiteralPath $f.FullName -Destination $x -Force};$s=Ler-Estado 901 $x;Conferir ($s.integra -eq 'nao') "carteira antiga aceita sem prova: integra $($s.integra)"
    Abrir $p '' 'Restaurar-versao.cmd';Conferir ((Numero "$p\Agent.cs") -eq 900) 'nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 900) 'reinstalou a P1 rejeitada'
    $s=Ler-Estado 900 (Copiar $dados);& $igual $s 'transicao depois da volta';$s=Ler-Estado 527 (Copiar $dados);& $igual $s '527 le os dados que passaram pela P1'
}
