# Tempo e memoria com o codigo de verdade repetido ate o tamanho pedido. So mede: os numeros dependem da maquina.
. (Join-Path $PSScriptRoot 'Codigo.ps1')
$m=Join-Path $base 'versoes';[IO.Directory]::CreateDirectory($m)|Out-Null;Juntar $repo "$m\base.cs" 900;Juntar (PastaTransicao "$m\base.cs" $m) "$m\cabe.cs" 900;$maior=[int][Math]::Min(8,[Math]::Floor(16777216/(Get-Item "$m\base.cs").Length))
function Medir([string]$p){
    $t=[Diagnostics.Stopwatch]::StartNew();$q=Start-Process powershell.exe -ArgumentList "-NoLogo -NoProfile -ExecutionPolicy Bypass -File `"$p\Atualizador.ps1`"" -PassThru -WindowStyle Hidden;$null=$q.Handle;$ps=0L;$comp=0L;$auto=0L;$r=@{}
    while(!$q.HasExited){
        $q.Refresh();try{$ps=[Math]::Max($ps,$q.PeakWorkingSet64)}catch{}
        foreach($x in Get-Process -Name csc,Candidate -ErrorAction SilentlyContinue){try{$gasto=(Get-Date)-$x.StartTime;if($x.Name -eq 'csc'){$comp=[Math]::Max($comp,$x.PeakWorkingSet64);$r.csc=[Math]::Max([double]$r.csc,$gasto.TotalSeconds)}else{$auto=[Math]::Max($auto,$x.PeakWorkingSet64);$r.auto=[Math]::Max([double]$r.auto,$gasto.TotalSeconds)}}catch{}}
        Start-Sleep -Milliseconds 40
    }
    $r.total=$t.Elapsed.TotalSeconds;$r.ps=$ps/1MB;$r.comp=$comp/1MB;$r.autoMb=$auto/1MB;$fim=(Get-Date).AddSeconds(10);while(!(Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue) -and (Get-Date) -lt $fim){Start-Sleep -Milliseconds 100}
    Get-Process -Name BNB-Intelligence-App -ErrorAction SilentlyContinue|ForEach-Object{$_.Kill();$_.WaitForExit()};return $r
}
$linhas=@('atualizador | codigo (bytes) | baixado (bytes) | total (s) | compilacao (s) | autoteste (s) | memoria do atualizador (MB) | memoria do compilador (MB) | reabrir sem novidade (s) | baixado ao reabrir')
foreach($x in @(@('antigo',1),@('novo',1),@('novo',2),@('novo',4),@('novo',$maior))){Caso "medida $($x[0]) x$($x[1])" {
    if($x[1] -eq 1){Copy-Item $(if($x[0] -eq 'antigo'){"$m\cabe.cs"}else{"$m\base.cs"}) "$m\v.cs" -Force}else{Multiplicar "$m\base.cs" "$m\v.cs" $x[1]}
    $script=if($x[0] -eq 'antigo'){$antigo}else{$novo};$p=Instalar 600 $script;$null=New-NetFirewallRule -DisplayName "medida $($script:n)" -Direction Outbound -Program "$p\BNB-Intelligence-App.exe" -Action Block
    $c=Canal;Publicar $c 899 (Programa 899);Publicar $c 900 ([IO.File]::ReadAllBytes("$m\v.cs"));$a=Medir $p;$log=[IO.File]::ReadAllText("$p\.atualizador\log.txt");Conferir ((Numero "$p\Agent.cs") -eq 900) $log;$baixou=$servidor.Bytes;$servidor.Zerar();$b=Medir $p
    $script:linhas+=("{0} | {1:N0} | {2:N0} | {3:N1} | {4:N1} | {5:N1} | {6:N0} | {7:N0} | {8:N1} | {9:N0}" -f $x[0],(Get-Item "$m\v.cs").Length,$baixou,$a.total,[double]$a.csc,[double]$a.auto,$a.ps,$a.comp,$b.total,$servidor.Bytes)
}}
$linhas|ForEach-Object{Write-Host $_}
Caso 'download a 5 Mbit por segundo' {
    foreach($x in @(@('antigo','update.json'),@('novo','v2/codigo-900.gz'))){
        $p=Instalar 600 $(if($x[0] -eq 'antigo'){$antigo}else{$novo});$null=New-NetFirewallRule -DisplayName "lento $($script:n)" -Direction Outbound -Program "$p\BNB-Intelligence-App.exe" -Action Block;$c=Canal;Publicar $c 899 (Programa 899);Publicar $c 900 ([IO.File]::ReadAllBytes($(if($x[0] -eq 'antigo'){"$m\cabe.cs"}else{"$m\base.cs"})));$f=New-Object Falha;$f.Taxa=625000;$servidor.Falhar($x[1],$f);$a=Medir $p;Conferir ((Numero "$p\Agent.cs") -eq 900) 'nao instalou'
        Write-Host ("  {0}: {1:N1} s no total, {2:N0} bytes" -f $x[0],$a.total,$servidor.Bytes);$servidor.Zerar()
    }
}
