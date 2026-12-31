Caso 'instala pelo canal novo, e o codigo passa de 2 MiB' {$p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 (Programa 602 3145728);Rodar $p;Estado $p 602 602 600;Conferir (($servidor.Vistos() -join ',') -eq 'v2/manifesto.json,v2/codigo-602.gz') "pediu $($servidor.Vistos())"}
Caso 'sem versao nova so le o manifesto e nao compila de novo' {
    $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Rodar $p;$antes=(Get-Item "$p\BNB-Intelligence-App.exe").LastWriteTimeUtc;$servidor.Zerar();Rodar $p;Estado $p 601 601 600
    Conferir (($servidor.Vistos() -join ',') -eq 'v2/manifesto.json') "pediu $($servidor.Vistos())";Conferir ((Get-Item "$p\BNB-Intelligence-App.exe").LastWriteTimeUtc -eq $antes) 'compilou sem precisar'
    [IO.File]::AppendAllText("$p\BNB-Intelligence-App.exe",'x');Rodar $p;Estado $p 601 601 600 'programa alterado';Conferir ($null -ne ([IO.File]::ReadAllText("$p\.atualizador\compilado.json")|ConvertFrom-Json).exe) 'registro da compilacao'
}
Caso 'aceita exatamente 16.777.216 bytes' {$p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);Publicar $c 602 (Programa 602 16777216);Rodar $p;Estado $p 602 602 600;Conferir ((Get-Item "$p\Agent.cs").Length -eq 16777216) 'tamanho'}
Recusa 'recusa 16.777.217 bytes' $novo {param($c) Forjar $c 601 (Programa 601 16777217)} 'acima do limite'
Recusa 'recusa pacote acima do limite compactado' $novo {param($c) Forjar $c 601 (Programa 601) @{gzip_size=6291457}} 'Manifesto incompativel'
Recusa 'assinatura de outra chave' $novo {param($c) Forjar $c 601 (Programa 601) @{} $outra} 'Assinatura digital INVALIDA'
Recusa 'manifesto alterado depois da assinatura' $novo {param($c) Forjar $c 601 (Programa 601);$e=[IO.File]::ReadAllText("$c\v2\manifesto.json")|ConvertFrom-Json;$m=$utf8.GetString([Convert]::FromBase64String($e.manifest)).Replace('601','699');[IO.File]::WriteAllText("$c\v2\manifesto.json",(@{manifest=[Convert]::ToBase64String($utf8.GetBytes($m));signature=$e.signature}|ConvertTo-Json -Compress))} 'Assinatura digital INVALIDA'
Recusa 'pacote trocado no canal' $novo {param($c) Forjar $c 601 (Programa 601);[IO.File]::WriteAllBytes("$c\v2\codigo-601.gz",(Gzip (Programa 601 0 'return 0;' '//outro')))} 'Integridade do pacote invalida|Resposta grande demais'
Recusa 'hash do codigo incorreto' $novo {param($c) Forjar $c 601 (Programa 601) @{sha256=('0'*64)}} 'Integridade do codigo invalida'
Recusa 'pacote que descompacta alem do tamanho assinado' $novo {param($c) $b=Programa 601 8388608;Forjar $c 601 $b @{size=1000}} 'Pacote maior que o tamanho assinado'
Recusa 'pacote que descompacta aquem do tamanho assinado' $novo {param($c) Forjar $c 601 (Programa 601) @{size=900000}} 'Pacote menor que o tamanho assinado'
Recusa 'arquivo que nao e gzip' $novo {param($c) $x=$utf8.GetBytes('nada disso e um gzip');Forjar $c 601 (Programa 601) @{} $privada $x} 'recusada'
foreach($x in @(@('outro produto',@{product='Outro'}),@('modo real',@{mode='real'}),@('formato 3',@{format=3}),@('versao negativa',@{version=-5}),@('versao texto',@{version='601a'}),@('sem hash',@{sha256=$null}),@('sem hash do pacote',@{gzip_sha256=$null}),@('sem tamanho',@{size=$null}),@('sem produto',@{product=$null}))){$muda=$x[1];Recusa "manifesto inconsistente: $($x[0])" $novo {param($c) Forjar $c 601 (Programa 601) $muda} 'incompativel|acima do limite'}
Recusa 'manifesto que nao e JSON' $novo {param($c) [IO.Directory]::CreateDirectory("$c\v2")|Out-Null;[IO.File]::WriteAllText("$c\v2\manifesto.json",'{"manifest":"abc')} 'recusada'
Recusa 'manifesto grande demais' $novo {param($c) [IO.Directory]::CreateDirectory("$c\v2")|Out-Null;[IO.File]::WriteAllText("$c\v2\manifesto.json",('x'*16385))} 'grande demais'
Recusa 'versao antiga no canal' $novo {param($c) Forjar $c 599 (Programa 599)} 'Sem atualizacao nova'
Recusa 'a mesma versao no canal' $novo {param($c) Forjar $c 600 (Programa 600 0 'return 0;' '//outro')} 'Sem atualizacao nova'

# ---- Rede
$corta=New-Object Falha;$corta.CortarEm=700;Recusa 'download interrompido no meio' $novo {param($c) Forjar $c 601 (Programa 601 0 'return 0;' ('//'+(-join(1..3000|ForEach-Object{[char](33+(Get-Random 90))}))));$servidor.Falhar('v2/codigo-601.gz',$corta)} 'recusada'
$semTam=New-Object Falha;$semTam.CortarEm=700;$semTam.SemTamanho=$true;Recusa 'arquivo incompleto, sem o servidor dizer o tamanho' $novo {param($c) Forjar $c 601 (Programa 601 0 'return 0;' ('//'+(-join(1..3000|ForEach-Object{[char](33+(Get-Random 90))}))));$servidor.Falhar('v2/codigo-601.gz',$semTam)} 'Integridade do pacote invalida'
$para=New-Object Falha;$para.Parar=15000;Recusa 'servidor que para de responder' $novo {param($c) Forjar $c 601 (Programa 601);$servidor.Falhar('v2/codigo-601.gz',$para)} 'recusada'
$erro=New-Object Falha;$erro.Status=500;Recusa 'erro 500 no manifesto nao cai para o canal antigo' $novo {param($c) Publicar $c 601 (Programa 601);$servidor.Falhar('v2/manifesto.json',$erro)} 'recusada'
$desvia=New-Object Falha;$desvia.Status=302;$desvia.Destino='https://raw.githubusercontent.com/teste/canal/updates/outro.gz';Recusa 'redirecionamento' $novo {param($c) Forjar $c 601 (Programa 601);Copy-Item "$c\v2\codigo-601.gz" "$c\outro.gz";$servidor.Falhar('v2/codigo-601.gz',$desvia)} 'Resposta inesperada'
Recusa 'pacote ausente' $novo {param($c) Forjar $c 601 (Programa 601);Remove-Item "$c\v2\codigo-601.gz"} 'Pacote ausente'
Recusa 'canal vazio' $novo {param($c)} 'Canal sem publicacao'
Caso 'sem o canal novo, le o antigo' {$p=Instalar 600;$c=Canal;Forjar1 $c 601 (Programa 601);Rodar $p;Estado $p 601 601 600;Conferir (($servidor.Vistos() -join ',') -eq 'v2/manifesto.json,update.json') "pediu $($servidor.Vistos())"}

# ---- Compilacao e autoteste
Recusa 'falha de compilacao' $novo {param($c) Forjar $c 601 (Programa 601 0 'return 0;' ' erro aqui')} 'Compilacao falhou'
Recusa 'falha no autoteste' $novo {param($c) Forjar $c 601 (Programa 601 0 'return 1;')} 'Auto-teste falhou'
Recusa 'autoteste que quebra' $novo {param($c) Forjar $c 601 (Programa 601 0 'Environment.FailFast("x");return 0;')} 'Auto-teste falhou'
Recusa 'autoteste que nunca termina' $novo {param($c) Forjar $c 601 (Programa 601 0 'System.Threading.Thread.Sleep(600000);return 0;')} 'Auto-teste excedeu 60 segundos'

# ---- Versao local
Caso 'sem maior-versao.txt, vale o numero do codigo local' {$p=Instalar 600;$c=Canal;Forjar $c 590 (Programa 590);[IO.File]::Delete("$p\.atualizador\maior-versao.txt");Rodar $p;Conferir ((Numero "$p\Agent.cs") -eq 600 -and $script:saida -match 'Sem atualizacao nova') 'instalou uma versao antiga';Forjar $c 601 (Programa 601);Rodar $p;Estado $p 601 601 600}
Caso 'maior-versao.txt ilegivel nao vira zero' {$p=Instalar 600;$c=Canal;Forjar $c 601 (Programa 601);[IO.File]::WriteAllText("$p\.atualizador\maior-versao.txt",'lixo');Rodar $p;Conferir ((Numero "$p\Agent.cs") -eq 600 -and (Abertas $p)[-1] -eq '600' -and $script:saida -match 'ilegivel') 'instalou sem saber a versao'}
Caso 'restaurar volta, nao reinstala a rejeitada e aceita a correcao' {
    $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601 1048576);Rodar $p;Estado $p 601 601 600;Rodar $p 'Restaurar-versao.cmd';Estado $p 600 601 600 'restaurada';Rodar $p;Estado $p 600 601 600 'reaberta'
    Publicar $c 602 (Programa 602);Rodar $p;Estado $p 602 602 600 'correcao'
}
Caso 'restaurar sem versao anterior nao muda nada' {$p=Instalar 600;$null=Canal;Rodar $p 'Restaurar-versao.cmd';Conferir ($script:saida -match 'Ainda nao ha versao anterior' -and (Numero "$p\Agent.cs") -eq 600) 'mudou'}
Caso 'agente aberto bloqueia a atualizacao' {
    $p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);$f=Join-Path $base 'aberto';[IO.Directory]::CreateDirectory($f)|Out-Null;Copy-Item "$env:WINDIR\System32\PING.EXE" "$f\BNB-Intelligence-App.exe" -Force
    $q=Start-Process "$f\BNB-Intelligence-App.exe" -ArgumentList '-n 60 127.0.0.1' -PassThru -WindowStyle Hidden
    try{$pi=Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$p\Atualizador.ps1`"" -PassThru -Wait -WindowStyle Hidden;Conferir ($pi.ExitCode -eq 1 -and (Numero "$p\Agent.cs") -eq 600) 'atualizou com o agente aberto'}finally{$q.Kill();$q.WaitForExit()}
}
Caso 'dois atualizadores ao mesmo tempo' {$p=Instalar 600;$c=Canal;Publicar $c 601 (Programa 601);$m=New-Object Threading.Mutex($false,'Local\BNBIntelligenceUpdater');$null=$m.WaitOne();try{Rodar $p}finally{$m.ReleaseMutex();$m.Dispose()};Conferir ((Numero "$p\Agent.cs") -eq 600 -and $script:saida -match 'Outra instancia') 'nao esperou';Rodar $p;Estado $p 601 601 600}
Caso 'verificar nao muda nada' {$p=Instalar 600;$antes=@(Get-ChildItem $p -Recurse -File|ForEach-Object{$_.FullName+(Hash $_.FullName)}) -join '|';$r=& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $novo -Verificar -Pasta $p;Conferir ($LASTEXITCODE -eq 0 -and "$r" -match 'BNB-Atualizador/2 pronto') "$r";Conferir ($antes -eq (@(Get-ChildItem $p -Recurse -File|ForEach-Object{$_.FullName+(Hash $_.FullName)}) -join '|')) 'mudou arquivos'}
