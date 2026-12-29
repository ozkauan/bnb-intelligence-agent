$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if(!(Test-Path -LiteralPath 'Agent.cs')){throw 'Extraia na pasta do agente.'}
$state=Join-Path $PSScriptRoot '.atualizador'
[IO.Directory]::CreateDirectory($state)|Out-Null
$key=Join-Path $state 'publica.xml'
$cfg=Join-Path $state 'canal.json'
if((Test-Path -LiteralPath $key) -or (Test-Path -LiteralPath $cfg)){throw 'Canal ja configurado ou configuracao incompleta. Nao substitua a chave sem suporte.'}
$repo=Read-Host 'Digite o repositorio GitHub publico (usuario/nome)'
if($repo -cnotmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$'){throw 'Formato invalido.'}
$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider(3072)
try{
    $rsa.PersistKeyInCsp=$false
    $private=$rsa.ToXmlString($true)
    Write-Host 'Abra Settings > Secrets and variables > Actions do seu repositorio.'
    Write-Host 'Crie o secret BNB_RELEASE_SIGNING_KEY. A chave de PUBLICACAO esta no clipboard.'
    Write-Host 'Cole somente nesse campo do GitHub. Nao envie no chat nem suba ao repositorio.'
    Set-Clipboard -Value $private
    $answer=Read-Host 'Depois de salvar o secret, digite SALVEI (ou Enter para cancelar)'
    Set-Clipboard -Value ' '
    if($answer -cne 'SALVEI'){Write-Host 'Cancelado; nenhuma chave local foi registrada.';exit 1}
    [IO.File]::WriteAllText($key,$rsa.ToXmlString($false))
    [IO.File]::WriteAllText($cfg,(@{repo=$repo}|ConvertTo-Json -Compress))
    Write-Host 'Canal configurado. A primeira atualizacao sera verificada ao abrir o agente.'
}finally{
    try{Set-Clipboard -Value ' '}catch{}
    $private=$null;$rsa.Dispose()
}
