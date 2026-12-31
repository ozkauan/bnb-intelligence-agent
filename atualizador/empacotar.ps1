# Assina uma versao e grava os arquivos do canal na pasta indicada. Usado por publicar.yml e pelos testes, que tem chave propria.
#   update.json         formato 1, para os atualizadores antigos: codigo de ate 2 MiB em Base64
#   v2\manifesto.json   formato 2: manifesto assinado, pequeno
#   v2\codigo-N.gz      codigo compactado da versao N, conferido pelo manifesto
# Codigo acima de 2 MiB sai so no formato 2. O update.json fica parado na ultima versao que os antigos aceitam, e ela
# precisa trazer o atualizador novo: sem isso, quem tem o antigo nunca mais receberia nada.
param([Parameter(Mandatory=$true)][string]$Fonte,[long]$Versao,[string]$Canal,[switch]$SoConferir)
$ErrorActionPreference='Stop'
$Limite1=2097152;$Limite2=16777216;$LimitePacote=6291456;$Marca='BNB-Atualizador/2'
$utf8=New-Object Text.UTF8Encoding($false)
function Hash([byte[]]$b){$sha=[Security.Cryptography.SHA256]::Create();try{([BitConverter]::ToString($sha.ComputeHash($b))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}}
function Manifesto($envelope){[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($envelope.manifest))|ConvertFrom-Json}
function Ler($path){[IO.File]::ReadAllText($path)|ConvertFrom-Json}

$codigo=[IO.File]::ReadAllBytes($Fonte)
if($codigo.Length -eq 0){throw 'Codigo vazio'}
if($codigo.Length -gt $Limite2){throw "Codigo com $($codigo.Length) bytes, acima do limite de $Limite2"}
$ms=New-Object IO.MemoryStream;$gz=New-Object IO.Compression.GZipStream($ms,[IO.Compression.CompressionLevel]::Optimal,$true)
$gz.Write($codigo,0,$codigo.Length);$gz.Dispose();$pacote=$ms.ToArray();$ms.Dispose()
if($pacote.Length -gt $LimitePacote){throw "Pacote com $($pacote.Length) bytes, acima do limite de $LimitePacote"}
$antigo=if($Canal){Join-Path $Canal 'update.json'};$pasta=if($Canal){Join-Path $Canal 'v2'};$novo=if($Canal){Join-Path $pasta 'manifesto.json'}
Write-Host "Codigo: $($codigo.Length) de $Limite2 bytes. Pacote: $($pacote.Length) de $LimitePacote. Atualizador antigo: ate $Limite1."
if($codigo.Length -gt $Limite1){
    if(!$Canal -or !(Test-Path -LiteralPath $antigo)){throw 'Codigo acima de 2 MiB sem canal antigo para conferir a versao de transicao'}
    $ultima=$utf8.GetString([Convert]::FromBase64String((Ler $antigo).payload))
    if($ultima.IndexOf($Marca,[StringComparison]::Ordinal) -lt 0){throw 'Codigo acima de 2 MiB, mas a versao no canal antigo nao traz o atualizador novo. Publique antes uma versao de transicao com ate 2 MiB'}
}
if($SoConferir){return}

if($Versao -le 500 -or $Versao -gt 999999999){throw 'Versao invalida'}
$dentro=[regex]::Match($utf8.GetString($codigo),'BuildNumber="([0-9]{1,9})"')
if($dentro.Success -and [long]$dentro.Groups[1].Value -ne $Versao){throw "O codigo diz ser a build $($dentro.Groups[1].Value), e a versao pedida e $Versao"}
foreach($f in @($antigo,$novo)){if((Test-Path -LiteralPath $f) -and $Versao -le [long](Manifesto (Ler $f)).version){throw 'Aumente release-version.txt antes de publicar'}}
if(!$env:SIGN_KEY){throw 'Chave de assinatura ausente'}

$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider
try{
    $rsa.PersistKeyInCsp=$false
    $rsa.FromXmlString($env:SIGN_KEY)
    function Assinar($dados,$extra){
        $bytes=$utf8.GetBytes(($dados|ConvertTo-Json -Compress))
        $sig=$rsa.SignData($bytes,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
        $extra.manifest=[Convert]::ToBase64String($bytes);$extra.signature=[Convert]::ToBase64String($sig)
        return $extra|ConvertTo-Json -Compress
    }
    $comum=@{product='BNB-Intelligence-Agent';mode='paper-only';version=$Versao;sha256=(Hash $codigo);size=$codigo.Length}
    $m1=if($codigo.Length -le $Limite1){Assinar ($comum+@{format=1}) @{payload=[Convert]::ToBase64String($codigo)}}
    $m2=Assinar ($comum+@{format=2;gzip_sha256=(Hash $pacote);gzip_size=$pacote.Length}) @{}
}finally{$rsa.Dispose()}

# O pacote da versao anterior fica, para quem ja leu o manifesto dela. Os mais antigos saem.
[IO.Directory]::CreateDirectory($pasta)|Out-Null
$ficam=@("codigo-$Versao.gz");if(Test-Path -LiteralPath $novo){$ficam+="codigo-$((Manifesto (Ler $novo)).version).gz"}
Get-ChildItem -LiteralPath $pasta -Filter 'codigo-*.gz'|Where-Object{$ficam -cnotcontains $_.Name}|Remove-Item -Force
[IO.File]::WriteAllBytes((Join-Path $pasta "codigo-$Versao.gz"),$pacote)
[IO.File]::WriteAllText($novo,$m2,$utf8)
if($m1){[IO.File]::WriteAllText($antigo,$m1,$utf8);Write-Host "Versao $Versao nos dois canais"}
else{Write-Host "Versao $Versao so no canal novo. O antigo continua na versao $((Manifesto (Ler $antigo)).version), com o atualizador novo"}
