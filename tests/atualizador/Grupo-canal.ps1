# Empacotar e publicar, com chave de teste e um repositorio local no lugar do GitHub.
function Espera([string]$nome,[string]$motivo,[scriptblock]$faz){Caso $nome {$erro='';try{& $faz}catch{$erro=$_.Exception.Message};Conferir ($erro -match $motivo) "esperado '$motivo', veio '$erro'"}}
Caso 'codigo de ate 2 MiB sai nos dois canais, e o pacote anterior fica' {
    $c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 (Programa 602);Publicar $c 603 (Programa 603 2097152)
    Conferir (((Get-ChildItem "$c\v2" -Name|Sort-Object) -join ',') -eq 'codigo-602.gz,codigo-603.gz,manifesto.json') "ficou $(Get-ChildItem "$c\v2" -Name)"
    $e=[IO.File]::ReadAllText("$c\update.json")|ConvertFrom-Json;$m=$utf8.GetString([Convert]::FromBase64String($e.manifest))|ConvertFrom-Json;Conferir ($m.format -eq 1 -and $m.version -eq 603 -and $m.size -eq 2097152) 'formato 1'
    Conferir (@($m.PSObject.Properties).Count -eq 6) 'o manifesto antigo ganhou campos'
}
Caso 'acima de 2 MiB o canal antigo nao muda' {$c=Canal;Publicar $c 601 (Programa 601);$h=Hash "$c\update.json";Publicar $c 602 (Programa 602 2097153);Conferir ((Hash "$c\update.json") -eq $h) 'update.json mudou';Conferir (Test-Path "$c\v2\codigo-602.gz") 'sem pacote novo'}
Espera 'acima de 2 MiB sem versao de transicao' 'nao traz o atualizador novo' {$c=Canal;Publicar $c 601 (Programa 601 0 'return 0;' '' 'versao sem o atualizador novo');Publicar $c 602 (Programa 602 2097153)}
Espera 'acima de 2 MiB em canal vazio' 'sem canal antigo' {$c=Canal;Publicar $c 601 (Programa 601 2097153)}
Espera 'acima de 16 MiB' 'acima do limite' {$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 (Programa 602 16777217)}
Espera 'pacote que quase nao comprime' 'Pacote com' {$b=New-Object byte[] 7340032;(New-Object Random 7).NextBytes($b);$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 $b}
Espera 'numero igual ao publicado' 'Aumente release-version' {$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 601 (Programa 601)}
Espera 'numero menor so no canal novo' 'Aumente release-version' {$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 603 (Programa 603 2097153);Publicar $c 602 (Programa 602)}
Espera 'numero diferente do que o codigo diz' 'diz ser a build 600' {$c=Canal;Publicar $c 601 (Programa 600)}
Caso 'ZIP distribuido igual a pasta atualizador' {
    $z=Join-Path $base 'zip';Expand-Archive -LiteralPath "$repo\downloads\BNB-AutoUpdater-Windows.zip" -DestinationPath $z -Force
    foreach($f in 'Atualizador.ps1','Configurar-canal.cmd','Configurar-canal.ps1','Instalar.cmd','LEIA-PRIMEIRO.txt','Restaurar-versao.cmd','novo-iniciar.cmd'){Conferir ((Hash "$z\$f") -eq (Hash "$repo\atualizador\$f")) $f}
}
Caso 'publicacao em um repositorio local, com conversao de linhas ligada' {
    $r=Join-Path $base 'git';$bare=Join-Path $base 'remoto.git';git init --quiet --bare $bare;git init --quiet $r;Push-Location $r
    try{
        git config core.autocrlf true;git config user.name teste;git config user.email teste@example.invalid;[IO.File]::WriteAllText("$r\principal.txt","da main`n");git add .;git commit --quiet -m um;git remote add origin $bare
        $env:SIGN_KEY=$privada;$i=0
        $envia={param($v,$cod) $script:n++;$f=Join-Path $base 'git-fonte.cs';[IO.File]::WriteAllBytes($f,$cod);& "$repo\atualizador\publicar-canal.ps1" -Fonte $f -Versao $v -Trabalho (Join-Path $base "trabalho $($script:n)")}
        & $envia 601 (Programa 601);& $envia 602 (Programa 602);& $envia 603 (Programa 603 3145728)
        $antes=git --git-dir $bare rev-parse updates;$erro='';try{& $envia 603 (Programa 603)}catch{$erro=$_.Exception.Message};Conferir ($erro -match 'Aumente') "erro: $erro";Conferir ($antes -eq (git --git-dir $bare rev-parse updates)) 'uma publicacao recusada chegou ao canal'
        Conferir ((git --git-dir $bare rev-list --count updates) -eq '3') 'historico do canal';Conferir (((git --git-dir $bare ls-tree -r --name-only updates) -join ',') -eq 'update.json,v2/codigo-602.gz,v2/codigo-603.gz,v2/manifesto.json') "arquivos: $(git --git-dir $bare ls-tree -r --name-only updates)"
        $sai=Join-Path $base 'clone do canal';git -c core.autocrlf=false clone --quiet --branch updates $bare $sai;$servidor.Raiz=$sai
        $p=Instalar 521 $antigo;Rodar $p;Estado $p 602 602 521 'antigo';$p=Instalar 521;Rodar $p;Estado $p 603 603 521 'novo'
    }finally{$env:SIGN_KEY=$null;Pop-Location}
}
