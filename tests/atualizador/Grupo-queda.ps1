# O processo e derrubado, ou uma escrita falha, em cada ponto da troca. Depois o atualizador intacto abre a mesma pasta.
foreach($modo in $Modo.Split(',')){
    $pontos=0;$voltou=0;$trocada=0
    Caso "atualizacao interrompida em cada escrita ($modo)" {
        for($k=1;$k -lt 60;$k++){
            $c=Canal;$p=Preparar $c $k
            Sabotar $p $k $modo;Rodar $p 'iniciar.cmd' ($modo -eq 'falha');if(!(Test-Path -LiteralPath "$p\.atualizador\sabotado.txt")){break}
            $onde=[IO.Path]::GetFileName([IO.File]::ReadAllText("$p\.atualizador\sabotado.txt")) -replace '\.[0-9a-f]{32}','';$script:pontos++
            if($modo -eq 'falha'){Conferir ($script:codigo -eq 0) "$k ($onde): nao abriu";$v=Numero "$p\Agent.cs";Conferir ((Abertas $p)[-1] -eq [string]$v) "$k ($onde): abriu outra versao que a do codigo"
                # Antes de abrir de novo: a tentativa que falhou nao pode ter custado a versao guardada.
                if($v -eq 601){Preservada $p "$k ($onde)";if((Numero "$p\.atualizador\flagra.cs") -eq 601){$script:trocada++}}else{Estado $p 602 602 601 "$k ($onde), logo depois"}}
            # Sem rede: a pasta precisa se recuperar sozinha.
            $servidor.Raiz=Join-Path $base 'nada';Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs";if($v -eq 601){$script:voltou++}
            Conferir ($script:codigo -eq 0 -and @(601,602) -contains $v) "$k ($onde): versao $v";Conferir ((Abertas $p)[-1] -eq [string]$v) "$k ($onde): abriu $((Abertas $p)[-1]) com codigo $v"
            if($v -eq 602){Estado $p 602 602 601 "$k ($onde), sozinha"}else{Preservada $p "$k ($onde), sozinha"}
            # Com rede: chega a versao nova, e a anterior guardada e a que funcionava.
            $servidor.Raiz=$c;Rodar $p;Estado $p 602 602 601 "$k ($onde), com rede"
            Rodar $p 'Restaurar-versao.cmd';Estado $p 601 602 601 "$k ($onde), restaurada"
        }
        Conferir ($script:pontos -ge 8) "so $($script:pontos) pontos";Write-Host "  $($script:pontos) pontos, $($script:voltou) voltaram a anterior e o resto concluiu a nova sem rede"
        if($modo -eq 'falha'){Conferir ($script:trocada -ge 2) "so $($script:trocada) falhas depois de anterior.cs trocado";Write-Host "  em $($script:trocada) pontos, anterior.cs ja tinha sido trocado quando a escrita falhou"}
    }
    $script:pontos=0;$script:voltou=0
}
if($Modo -eq 'meio'){Caso 'restauracao interrompida em cada escrita' {
    for($k=1;$k -lt 60;$k++){
        $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Rodar $p;Sabotar $p $k 'cai';Rodar $p 'Restaurar-versao.cmd';if(!(Test-Path -LiteralPath "$p\.atualizador\sabotado.txt")){break}
        Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs";Conferir (@(600,601) -contains $v -and (Abertas $p)[-1] -eq [string]$v) "$k versao $v";Rodar $p 'Restaurar-versao.cmd';Estado $p 600 601 600 "$k";$script:pontos++
    };Conferir ($script:pontos -ge 5) "so $($script:pontos) pontos"
}}
if($Modo -eq 'falha'){
    $noNumero='$path -like "*maior-versao.txt*" -and !$global:queda -and !$global:feito -and ($global:feito=1)'
    Caso 'a 600 guardada sobrevive a falha da 602 ao gravar maior-versao.txt' {
        $c=Canal;$p=Preparar $c;Sabotar $p 0 'falha' $noNumero;Rodar $p
        Conferir ([IO.File]::ReadAllText("$p\.atualizador\sabotado.txt") -match 'maior-versao\.txt') 'falhou em outro ponto';Conferir ((Numero "$p\.atualizador\flagra.cs") -eq 601) 'anterior.cs ainda nao tinha sido trocado'
        Conferir ($script:saida -match 'Troca dos arquivos falhou') 'nao avisou';Preservada $p 'falha no numero'
    }
    Caso 'a primeira atualizacao que falha nao deixa uma versao anterior falsa' {$p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Sabotar $p 0 'falha' $noNumero;Rodar $p;Estado $p 600 600;Conferir (!(Test-Path -LiteralPath "$p\.atualizador\anterior.cs")) 'guardou como anterior a versao em uso'}
    Caso 'a troca que nao consegue ser encerrada tambem devolve a 600 guardada' {
        $c=Canal;$p=Preparar $c;$t=[IO.File]::ReadAllText($novo);$fim="    [IO.File]::Delete(`$ready);Remove-Item -LiteralPath `$swap";if($t.IndexOf($fim) -lt 0){throw 'atualizador mudou, ajuste a sabotagem'}
        [IO.File]::WriteAllText("$p\Atualizador.ps1",$t.Replace($fim,"    throw 'Arquivo em uso (simulado)'`n"+$fim),$utf8);Rodar $p;Conferir ($script:saida -match 'Arquivo em uso') 'nao falhou';Preservada $p 'no fim da troca' $false
    }
    Caso 'queda com a 600 ja trocada, e a preparacao danificada: a volta devolve a 600' {
        $c=Canal;$p=Preparar $c;Sabotar $p 0 'cai' $noNumero;Rodar $p 'iniciar.cmd' $false;Conferir ((Numero "$p\.atualizador\anterior.cs") -eq 601) 'anterior.cs ainda nao tinha sido trocado'
        [IO.File]::WriteAllText("$p\.atualizador\troca\novo.exe",'danificado');Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;$servidor.Raiz=Join-Path $base 'nada';Rodar $p;Conferir ($script:saida -match 'Voltando a versao anterior') 'nao voltou';Preservada $p 'preparacao danificada'
    }
    Caso 'queda em cada escrita da volta' {
        for($k=1;$k -lt 30;$k++){
            $c=Canal;$p=Preparar $c $k;Sabotar $p $k 'desfaz' $noNumero;Rodar $p 'iniciar.cmd' $false;if(!(Test-Path -LiteralPath "$p\.atualizador\desfazendo.txt")){break}
            $script:quedas++;$servidor.Raiz=Join-Path $base 'nada';Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs"
            if($v -eq 602){Estado $p 602 602 601 "volta $k"}else{Preservada $p "volta $k"}
        };Conferir ($script:quedas -ge 6) "so $($script:quedas) quedas";Write-Host "  $($script:quedas) quedas durante a volta"
    }
    Caso 'escrita que falha e continua falhando' {
        for($k=1;$k -lt 60;$k++){
            $c=Canal;$p=Preparar $c $k;Sabotar $p $k 'falha' "`$global:conta -ge $k";Rodar $p;if(!(Test-Path -LiteralPath "$p\.atualizador\sabotado.txt")){break}
            $script:presas++;$servidor.Raiz=Join-Path $base 'nada';Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;$v=Numero "$p\Agent.cs"
            if($v -eq 602){Estado $p 602 602 601 "sem espaco $k"}else{Preservada $p "sem espaco $k" $false}
        };Conferir ($script:presas -ge 8) "so $($script:presas) pontos";Write-Host "  $($script:presas) pontos"
    }
}
