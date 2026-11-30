#Requires -Version 7.4
$ErrorActionPreference = 'Stop'

if (-not $IsWindows) { throw 'O SQL Server LocalDB deste kit exige Windows.' }

foreach ($comando in 'dotnet', 'SqlLocalDB', 'sqlcmd') {
    if (-not (Get-Command $comando -CommandType Application -ErrorAction SilentlyContinue)) {
        throw "Comando ausente no PATH: $comando. Consulte docs/GuiaImplantacao.md."
    }
}

$sdks = & dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($sdks -match '^10\.0\.')) {
    throw 'Instale o SDK .NET 10.'
}
$localdb = & SqlLocalDB versions
if ($LASTEXITCODE -ne 0 -or -not $localdb) { throw 'Nenhuma versão do LocalDB foi encontrada.' }

& dotnet dev-certs https --check --trust | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'Em uma sessão do Windows, execute dotnet dev-certs https --trust e aceite o certificado de desenvolvimento.'
}

Write-Host 'PowerShell 7.4+, SDK .NET 10, LocalDB, sqlcmd e certificado HTTPS disponíveis.'
