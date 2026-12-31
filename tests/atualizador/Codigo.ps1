# Juntar, compilar e aumentar o codigo de verdade do programa.
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
function Juntar([string]$de,[string]$para,[long]$numero=0){
    & "$de\juntar.ps1" -Saida $para|Out-Null
    if($numero){$t=[IO.File]::ReadAllText($para,$utf8);$n=([regex]'BuildNumber="\d+"').Replace($t,"BuildNumber=`"$numero`"",1);if($n -ceq $t){throw 'sem numero'};[IO.File]::WriteAllText($para,$n,$utf8)}
}
function Csc([string]$saida,[string]$principal,[string[]]$fontes){
    & "$fx\csc.exe" /nologo /codepage:65001 /langversion:5 /target:exe /platform:x64 /optimize+ /nowarn:0649,0169,0414,0618,0162 "/main:BNBIntelligence.$principal" "/out:$saida" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" $fontes|Select-String 'error'|Write-Host
    if($LASTEXITCODE -ne 0){throw "nao compilou $saida"}
}
# O mesmo codigo repetido em outros espacos de nomes, para ter um programa maior que compila de verdade.
function Multiplicar([string]$de,[string]$para,[int]$vezes){
    $linhas=[IO.File]::ReadAllLines($de,$utf8);$i=0;while($linhas[$i] -cmatch '^using '){$i++}
    $topo=$linhas[0..($i-1)] -join "`n";$corpo=$linhas[$i..($linhas.Length-1)] -join "`n";$sb=New-Object Text.StringBuilder;$null=$sb.Append($topo).Append("`n").Append($corpo).Append("`n")
    for($k=2;$k -le $vezes;$k++){$null=$sb.Append($corpo.Replace('namespace BNBIntelligence ',"namespace BNBIntelligence$k ").Replace('static void Main(string[] args)','static void Principal(string[] args)').Replace('BuildNumber="','BuildNumber=""+"')).Append("`n")}
    [IO.File]::WriteAllText($para,$sb.ToString(),$utf8)
}
