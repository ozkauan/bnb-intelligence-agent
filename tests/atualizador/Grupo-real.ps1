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
Csc "$m\passo900.exe" 'Passo' @("$m\900.cs","$t\tests\*.cs","$PSScriptRoot\Passo.cs");Csc "$m\testes.exe" 'Resistencia' @("$m\900.cs","$t\tests\*.cs");Csc "$m\passo901.exe" 'Passo' @("$m\atual.cs","$repo\tests\*.cs","$PSScriptRoot\Passo.cs")
# A coorte que a transicao da a uma pasta nova: a do proprio codigo dela, com os mesmos parametros.
$propria=(Ler-Estado 900 (Join-Path $base 'pasta nova da transicao') 6 'compra gb5').coorte

foreach($v in 526,527){Caso "build $v, atualizador antigo, transicao, troca do atualizador, codigo de 4 MB e volta" {
    $p=Instalar $v $antigo;Copy-Item "$m\$v.cs" "$p\Agent.cs" -Force;foreach($d in 'Inbound','Outbound'){$null=New-NetFirewallRule -DisplayName "teste $v $d" -Direction $d -Program "$p\BNB-Intelligence-App.exe" -Action Block}
    if(Test-Path -LiteralPath $dados){Remove-Item -LiteralPath $dados -Recurse -Force} # pasta criada por este proprio teste, em uma maquina descartavel
    $s0=Ler-Estado $v $dados 9 'compra gb5';python -I "$PSScriptRoot\envelhecer.py" $dados 40;if($LASTEXITCODE -ne 0){throw 'envelhecer'};$h0=Historico $dados;Conferir ($h0.Count -gt 0) 'sem historico permanente'
    $igual={param($s,$nota,$coorte=$s0.coorte) foreach($k in 'motor','caixa','posicoes','operacoes','gb','cota'){Conferir ($s[$k] -eq $s0[$k]) "$nota $k`: $($s[$k]), era $($s0[$k])"};Conferir ($s.coorte -eq $coorte) "$nota coorte: $($s.coorte), esperada $coorte";$r=Continua $h0 $dados;Conferir ($r -eq '') "$nota historico $r"}
    $c=Canal;Publicar $c 900 ([IO.File]::ReadAllBytes("$m\900.cs"))
    # Uma copia mostra o que a versao nova leria logo depois da antiga, sem gastar a passagem.
    $s=Ler-Estado 900 (Copiar $dados);& $igual $s 'leitura direta';Conferir ([double]$s.trecho -ge 40 -and $s.veredito -eq 'Compatible') "estabilidade seguida: $($s.trecho) h, $($s.veredito)"
    Abrir $p "`$r=& `"`$m\testes.exe`" --trocar-atualizador `"$p`";Conferir (`$LASTEXITCODE -eq 0) `"troca: `$r`""
    Conferir ((Numero "$p\Agent.cs") -eq 900 -and [IO.File]::ReadAllText("$p\.atualizador\maior-versao.txt") -eq '900') "nao chegou a transicao: $($script:saida)";Conferir ((Hash "$p\Atualizador.ps1") -eq (Hash $novo)) 'atualizador nao trocado'
    $s=Ler-Estado 900 (Copiar $dados);& $igual $s 'na transicao';$e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir ([double]$e.Cohorts[0].ValidSeconds -ge 144000) "observacao acumulada: $($e.Cohorts[0].ValidSeconds) s"
    Publicar $c 901 ([IO.File]::ReadAllBytes("$m\901.cs"));Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 901 -and (Numero "$p\.atualizador\anterior.cs") -eq 900) "nao chegou a versao grande: $($script:saida)";$s=Ler-Estado 901 (Copiar $dados);& $igual $s 'na versao grande';Conferir ($s.veredito -ne 'NewCohort' -and $s.veredito -ne 'Unknown') "a versao grande abriu outra coorte: $($s.veredito)"
    # A transicao e mais antiga e nao conhece provas posteriores. Se o codigo de decisao mudou, ela volta para a coorte do proprio codigo, e nunca continua a da versao nova.
    $d=Ler-Estado 900 (Copiar $dados);$volta=if($d.veredito -eq 'NewCohort'){$propria}else{$s0.coorte};& $igual $d 'a transicao le a versao grande' $volta
    Abrir $p '' 'Restaurar-versao.cmd';Conferir ((Numero "$p\Agent.cs") -eq 900) 'nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 900) 'reinstalou a rejeitada';$s=Ler-Estado 900 (Copiar $dados);& $igual $s 'depois da volta' $volta;$e=[IO.File]::ReadAllText("$dados\estabilidade-v1.json")|ConvertFrom-Json;Conferir (@($e.Cohorts|Where-Object{[double]$_.ValidSeconds -ge 144000}).Count -ge 1) 'a observacao acumulada da primeira coorte sumiu'
    $s=Ler-Estado 901 (Copiar $dados);& $igual $s 'versao grande de novo, depois da volta' $volta
    # O atualizador antigo de volta, com o programa novo: nada baixa de novo e o programa abre.
    Abrir $p '' 'Restaurar-atualizador.cmd';Conferir ((Hash "$p\Atualizador.ps1") -eq (Hash $antigo)) 'atualizador nao voltou';Abrir $p;Conferir ((Numero "$p\Agent.cs") -eq 900 -and $script:saida -match 'Sem atualizacao nova') 'o antigo mudou a versao'
}}
