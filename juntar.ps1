# Junta src\*.cs em um unico Agent.cs, na ordem dos nomes.
# Os atualizadores instalados so aceitam um arquivo de codigo, por isso a publicacao usa esta versao junta.
param([string]$Saida=(Join-Path $PSScriptRoot 'Agent.cs'))
$ErrorActionPreference='Stop'
$utf8=New-Object Text.UTF8Encoding($false,$true)
$usings=New-Object Collections.Generic.List[string]
$corpo=New-Object Collections.Generic.List[string]
$arquivos=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs'|Sort-Object Name)
if($arquivos.Count -eq 0){throw 'Nenhum arquivo em src'}
foreach($arquivo in $arquivos){
    $topo=$true
    foreach($linha in ([IO.File]::ReadAllText($arquivo.FullName,$utf8).TrimEnd() -split "`r?`n")){
        if($topo -and $linha -cmatch '^using [A-Za-z0-9_.]+;\s*$'){
            $u=$linha.TrimEnd()
            if(!$usings.Contains($u)){$usings.Add($u)}
            continue
        }
        if($topo -and $linha.Trim() -eq ''){continue}
        if($topo){$topo=$false;$corpo.Add('');$corpo.Add('// '+$arquivo.Name)}
        $corpo.Add($linha)
    }
}
$destino=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Saida)
[IO.File]::WriteAllText($destino,(($usings+$corpo) -join "`n")+"`n",$utf8)
Write-Host "$($arquivos.Count) arquivos juntados em $destino"
