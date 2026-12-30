# Compila o programa e os testes em RUNNER_TEMP. Usado pelos trabalhos de verificar.yml, que so testam. Nunca publica.
# Mantenha a compilacao igual a de publicar.yml.
$ErrorActionPreference='Stop'
# Com o codigo dividido em src/, juntar.ps1 gera o Agent.cs unico.
$fonte='Agent.cs'
if(Test-Path .\juntar.ps1){
  $fonte="$env:RUNNER_TEMP\Agent.cs"
  .\juntar.ps1 -Saida $fonte
  if(!(Test-Path $fonte)){throw 'juntar.ps1 nao gerou Agent.cs'}
}
# Mesma conferencia da publicacao: ate 2 MiB vai para todos. Acima disso, so depois da versao de transicao estar no canal.
git fetch --quiet --depth=1 origin updates; if($LASTEXITCODE -ne 0){throw 'Nao foi possivel ler o canal'}
git -c core.autocrlf=false worktree add --quiet --detach "$env:RUNNER_TEMP\canal" FETCH_HEAD; if($LASTEXITCODE -ne 0){throw 'Nao foi possivel ler o canal'}
# Rodada P1: o codigo passa de 2 MiB antes de a versao de transicao estar no canal. Isso impede publicar, e nao testar.
# So essa recusa vira aviso aqui. A recusa que vale e a de publicar.yml, que continua igual, e as outras seguem parando a verificacao.
try{.\atualizador\empacotar.ps1 -Fonte $fonte -Canal "$env:RUNNER_TEMP\canal" -SoConferir}
catch{if("$_" -notlike '*Publique antes uma versao de transicao*'){throw};Write-Host "::warning title=Ainda nao pode ser publicado::$_"}
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /langversion:5 /target:winexe /platform:x64 /optimize+ "/out:$env:RUNNER_TEMP\Candidate.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" $fonte
if($LASTEXITCODE -ne 0){throw 'Compilacao falhou'}
# Mesmo codigo mais tests/, so para verificacao: nunca e publicado.
& "$fx\csc.exe" /nologo /codepage:65001 /langversion:5 /target:exe /platform:x64 /optimize+ /main:BNBIntelligence.Resistencia "/out:$env:RUNNER_TEMP\Testes.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" $fonte tests\*.cs
if($LASTEXITCODE -ne 0){throw 'Compilacao dos testes falhou'}
