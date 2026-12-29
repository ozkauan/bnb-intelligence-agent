# O processo e derrubado, ou uma escrita falha, em cada ponto da troca. Depois o atualizador intacto abre a mesma pasta.
foreach($modo in $Modo.Split(',')){
    $pontos=0;$voltou=0
    Caso "atualizacao interrompida em cada escrita ($modo)" {
        for($k=1;$k -lt 60;$k++){
            $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Rodar $p;Estado $p 601 601 600 "preparo $k";Publicar $c 602 (Programa 602)
            Sabotar $p $k $modo;Rodar $p 'iniciar.cmd' ($modo -eq 'falha');if(!(Test-Path -LiteralPath "$p\.atualizador\sabotado.txt")){break}
            $onde=[IO.Path]::GetFileName([IO.File]::ReadAllText("$p\.atualizador\sabotado.txt")) -replace '\.[0-9a-f]{32}','';$script:pontos++
            if($modo -eq 'falha'){Conferir ($script:codigo -eq 0) "$k ($onde): nao abriu";$v=Numero "$p\Agent.cs";Conferir ((Abertas $p)[-1] -eq [string]$v) "$k ($onde): abriu outra versao que a do codigo"}
            # Sem rede: a pasta precisa se recuperar sozinha.
            $servidor.Raiz=Join-Path $base 'nada';Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs";if($v -eq 601){$script:voltou++}
            Conferir ($script:codigo -eq 0 -and @(601,602) -contains $v) "$k ($onde): versao $v";Conferir ((Abertas $p)[-1] -eq [string]$v) "$k ($onde): abriu $((Abertas $p)[-1]) com codigo $v"
            if($v -eq 602){Estado $p 602 602 601 "$k ($onde), sozinha"}
            # Com rede: chega a versao nova, e a anterior guardada e a que funcionava.
            $servidor.Raiz=$c;Rodar $p;Estado $p 602 602 601 "$k ($onde), com rede"
            Rodar $p 'Restaurar-versao.cmd';Estado $p 601 602 601 "$k ($onde), restaurada"
        }
        Conferir ($script:pontos -ge 8) "so $($script:pontos) pontos";Write-Host "  $($script:pontos) pontos, $($script:voltou) voltaram a anterior e o resto concluiu a nova sem rede"
    }
    $script:pontos=0;$script:voltou=0
}
if($Modo -eq 'meio'){Caso 'restauracao interrompida em cada escrita' {
    for($k=1;$k -lt 60;$k++){
        $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Rodar $p;Sabotar $p $k 'cai';Rodar $p 'Restaurar-versao.cmd';if(!(Test-Path -LiteralPath "$p\.atualizador\sabotado.txt")){break}
        Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs";Conferir (@(600,601) -contains $v -and (Abertas $p)[-1] -eq [string]$v) "$k versao $v";Rodar $p 'Restaurar-versao.cmd';Estado $p 600 601 600 "$k";$script:pontos++
    };Conferir ($script:pontos -ge 5) "so $($script:pontos) pontos"
}}
