# Disco pequeno de verdade: um volume NTFS de 300 MB em arquivo.
$vhd=Join-Path $env:RUNNER_TEMP 'pequeno.vhd';$roteiro=Join-Path $env:RUNNER_TEMP 'disco.txt'
[IO.File]::WriteAllText($roteiro,"create vdisk file=`"$vhd`" maximum=300 type=fixed`r`nselect vdisk file=`"$vhd`"`r`nattach vdisk`r`ncreate partition primary`r`nformat fs=ntfs quick label=pequeno`r`nassign letter=T`r`n");diskpart /s $roteiro|Select-Object -Last 3
if(!(Test-Path 'T:\')){throw 'o disco pequeno nao foi criado'}
$cheio=$base;$script:base='T:\inst';[IO.Directory]::CreateDirectory($base)|Out-Null
function Livre{(New-Object IO.DriveInfo('T')).AvailableFreeSpace}
function Encher([long]$deixar){$n=(Livre)-$deixar;if($n -gt 0){$f=New-Object IO.FileStream('T:\enchimento.bin',[IO.FileMode]::Create);try{$f.SetLength($n);$f.Seek($n-1,[IO.SeekOrigin]::Begin)|Out-Null;$f.WriteByte(1)}finally{$f.Dispose()}}}
try{
    Caso 'espaco insuficiente e percebido antes de baixar o pacote' {$p=Instalar 600;Rodar $p;$c=Canal;Publicar $c 601 (Programa 601 2097152);Encher 40MB;Rodar $p;Estado $p 600 600;Conferir ($script:saida -match 'Espaco em disco insuficiente') 'motivo';Conferir (($servidor.Vistos() -notcontains 'v2/codigo-601.gz')) 'baixou o pacote';Remove-Item 'T:\enchimento.bin';Rodar $p;Estado $p 601 601 600 'com espaco'}
    foreach($mb in 9,7,5,3,1){Caso "disco cheio no meio, com $mb MB livres e a conferencia previa desligada" {
        $p=Instalar 600;$c=Canal;Rodar $p;Publicar $c 601 (Programa 601 2097152);$t=[IO.File]::ReadAllText($novo);[IO.File]::WriteAllText("$p\Atualizador.ps1",$t.Replace('6*[long]$m.size+$Folga','0'),$utf8);Encher ($mb*1MB);Rodar $p
        $v=Numero "$p\Agent.cs";Conferir (@(600,601) -contains $v -and (Abertas $p)[-1] -eq [string]$v) "versao $v abriu $((Abertas $p)[-1])";Write-Host "  ficou na $v";Remove-Item 'T:\enchimento.bin';Copy-Item -LiteralPath $novo -Destination "$p\Atualizador.ps1" -Force;Rodar $p;Estado $p 601 601 600 'depois de liberar'
    }}
}finally{[IO.File]::WriteAllText($roteiro,"select vdisk file=`"$vhd`"`r`ndetach vdisk`r`n");diskpart /s $roteiro|Out-Null;$script:base=$cheio}
