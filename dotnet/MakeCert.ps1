$basePath = Resolve-Path(Join-Path $MyInvocation.MyCommand.Path "../../")
$srcPath = (Join-Path $basePath "certificates")
New-Item -ItemType Directory -Force $srcPath | Out-Null


$algorithm = [System.Security.Cryptography.RSA]::Create(2048)
$subject = New-Object System.Security.Cryptography.X509Certificates.X500DistinguishedName("CN=OmniAgent Encryption Certificate")

$request = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest($subject, $algorithm, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
$request.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509KeyUsageExtension([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment, $true)))

$certificate = $request.CreateSelfSigned([System.DateTimeOffset]::UtcNow,[System.DateTimeOffset]::UtcNow.AddYears(2))
[System.IO.File]::WriteAllBytes((Join-Path $srcPath "encryption-certificate.pfx"),$certificate.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, ""))


$algorithm = [System.Security.Cryptography.RSA]::Create(2048)
$subject = New-Object System.Security.Cryptography.X509Certificates.X500DistinguishedName("CN=OmniAgent Signing Certificate")

$request = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest($subject, $algorithm, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
$request.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509KeyUsageExtension([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true)))

$certificate = $request.CreateSelfSigned([System.DateTimeOffset]::UtcNow,[System.DateTimeOffset]::UtcNow.AddYears(2))
[System.IO.File]::WriteAllBytes((Join-Path $srcPath "signing-certificate.pfx"),$certificate.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, ""))
