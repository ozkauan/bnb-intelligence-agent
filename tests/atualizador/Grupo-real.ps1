# O codigo de verdade: 526 e 527 publicadas, o atualizador antigo, a transicao (este PR, ou o PR 37 se este ja passou de 2 MiB) e o atualizador novo acima de 2 MiB.
# Os dados sao ficticios. O programa abre a janela, com a rede cortada pelo firewall, e e fechado como o usuario faz.
. (Join-Path $PSScriptRoot 'Codigo.ps1')
. (Join-Path $PSScriptRoot 'Ajuda-real.ps1')
$velhas=@{526='c0e001a';527='09ec19d'}
$m=Join-Path $base 'versoes';[IO.Directory]::CreateDirectory($m)|Out-Null
foreach($v in 526,527){git -C $repo worktree add --quiet --detach "$m\w$v" $velhas[$v];if($LASTEXITCODE -ne 0){throw 'git'};Juntar "$m\w$v" "$m\$v.cs"}
Juntar $repo "$m\atual.cs" 901;$t=PastaTransicao "$m\atual.cs" $m;Juntar $t "$m\900.cs" 900;Multiplicar "$m\atual.cs" "$m\901.cs" 2
Write-Host "526: $((Get-Item "$m\526.cs").Length) bytes, 527: $((Get-Item "$m\527.cs").Length), esta versao: $((Get-Item "$m\atual.cs").Length), transicao: $((Get-Item "$m\900.cs").Length), versao grande: $((Get-Item "$m\901.cs").Length)"
foreach($v in 526,527){Csc "$m\passo$v.exe" 'Passo' @("$m\$v.cs","$m\w$v\tests\*.cs","$PSScriptRoot\Passo.cs")}
Csc "$m\passo900.exe" 'Passo' @("$m\900.cs","$t\tests\*.cs","$PSScriptRoot\Passo.cs");Csc "$m\testes.exe" 'Resistencia' @("$m\900.cs","$t\tests\*.cs")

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
