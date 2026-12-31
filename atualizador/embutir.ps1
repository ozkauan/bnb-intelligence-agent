# Grava o Atualizador.ps1 dentro do programa, em src\140-AtualizadorTexto.cs. Rode depois de qualquer mudanca no Atualizador.ps1: um teste compara os dois.
$utf8=New-Object Text.UTF8Encoding($false)
$texto=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Atualizador.ps1')).Replace("`r",'')
$cs="namespace BNBIntelligence {`n // Gerado por atualizador\embutir.ps1. Nao edite aqui.`n static partial class Updater {`n  static readonly string Script=@`""+$texto.Replace('"','""')+"`".Replace(`"\r`",`"`");`n }`n}`n"
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '..\src\140-AtualizadorTexto.cs').Replace('\',[IO.Path]::DirectorySeparatorChar),$cs,$utf8)
