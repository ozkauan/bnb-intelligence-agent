# O atualizador que ja esta instalado, byte a byte igual ao distribuido.
Conferir ((Hash $antigo) -eq 'ba78de32f1154a84590f94f467b5021c77d374f0951cc614438b97f8607e1937') 'Atualizador-1.ps1 nao e o distribuido'
Caso 'antigo recebe pacote compativel, com o canal novo ao lado' {$p=Instalar 600 $antigo;$c=Canal;Publicar $c 601 (Programa 601);Conferir (Test-Path "$c\v2\codigo-601.gz") 'canal novo';Rodar $p;Estado $p 601 601 600;Conferir (($servidor.Vistos() -join ',') -eq 'update.json') "pediu $($servidor.Vistos())"}
Caso 'antigo aceita exatamente 2.097.152 bytes' {$p=Instalar 600 $antigo;$c=Canal;Publicar $c 601 (Programa 601 2097152);Rodar $p;Estado $p 601 601 600;Conferir ((Get-Item "$p\Agent.cs").Length -eq 2097152) 'tamanho'}
Recusa 'antigo recusa 2.097.153 bytes' $antigo {param($c) Forjar1 $c 601 (Programa 601 2097153)} 'Integridade do codigo invalida'
Recusa 'antigo recusa o formato 2' $antigo {param($c) Forjar1 $c 601 (Programa 601) @{format=2}} 'Manifesto incompat'
Caso 'antigo com o canal parado na transicao, enquanto o novo segue acima de 2 MiB' {
    $p=Instalar 521 $antigo;$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 (Programa 602 3145728);Publicar $c 640 (Programa 640 3145728)
    Rodar $p;Estado $p 601 601 521;Rodar $p;Estado $p 601 601 521 'segunda abertura'
    # Instalacao manual do ZIP por cima, com o Instalar.cmd de verdade
    $z=Join-Path $base 'zip';Expand-Archive -LiteralPath "$repo\downloads\BNB-AutoUpdater-Windows.zip" -DestinationPath $p -Force;Rodar $p 'Instalar.cmd';Conferir ((Hash "$p\Atualizador.ps1") -eq (Hash $novo)) 'o ZIP nao traz o atualizador novo'
    Rodar $p;Estado $p 640 640 601 'depois do ZIP'
}
Caso 'defeito conhecido do antigo: uma queda no meio da troca perde a versao anterior' {
    # Documenta o que o novo corrige. O antigo grava o codigo novo antes do numero da versao, sem registro da troca.
    $p=Instalar 600 $antigo;$c=Canal;Publicar $c 601 (Programa 601);$t=[IO.File]::ReadAllText($antigo);$alvo='AtomicBytes $source $payload'+"`n";if($t.IndexOf($alvo) -lt 0){throw 'texto'}
    [IO.File]::WriteAllText("$p\Atualizador.ps1",$t.Replace($alvo,$alvo+'Stop-Process -Id $PID -Force;Start-Sleep 9'+"`n"),$utf8);Rodar $p;Copy-Item -LiteralPath $antigo -Destination "$p\Atualizador.ps1" -Force;Rodar $p
    Conferir ((Numero "$p\Agent.cs") -eq 601 -and (Numero "$p\.atualizador\anterior.cs") -eq 601) 'o antigo mudou de comportamento'
}
