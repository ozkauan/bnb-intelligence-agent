# Assina e envia uma versao para a branch updates, em uma pasta separada. So publicar.yml usa com o repositorio real.
param([Parameter(Mandatory=$true)][string]$Fonte,[Parameter(Mandatory=$true)][long]$Versao,[Parameter(Mandatory=$true)][string]$Trabalho,[string]$Remoto='origin')
$ErrorActionPreference='Stop'
function GitOk{& git -c core.autocrlf=false @args;if($LASTEXITCODE -ne 0){throw "Falha git: $args"}}
# O git escreve avisos na saida de erro. No PowerShell 5.1 isso so para o script quando a saida e redirecionada, entao ela nao e.
git ls-remote --exit-code --heads $Remoto updates
$existe=$LASTEXITCODE
if($existe -eq 0){
    GitOk fetch --quiet $Remoto updates
    GitOk worktree add --quiet --detach $Trabalho FETCH_HEAD
    if(!(Test-Path -LiteralPath (Join-Path $Trabalho 'update.json'))){throw 'Canal existente sem manifesto'}
}elseif($existe -eq 2){
    GitOk worktree add --quiet --detach $Trabalho HEAD
    Push-Location $Trabalho;try{GitOk switch --quiet --orphan updates}finally{Pop-Location}
}else{throw 'Nao foi possivel consultar branch updates'}
try{& (Join-Path $PSScriptRoot 'empacotar.ps1') -Fonte $Fonte -Versao $Versao -Canal $Trabalho}finally{$env:SIGN_KEY=$null} # a chave nao passa para o git
Push-Location $Trabalho
try{
    GitOk add --all update.json v2
    GitOk -c user.name=bnb-release -c user.email=actions@users.noreply.github.com commit --quiet -m "Paper release $Versao"
    GitOk push $Remoto HEAD:refs/heads/updates
}finally{Pop-Location}
