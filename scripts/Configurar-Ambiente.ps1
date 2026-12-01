#Requires -Version 7.4
[CmdletBinding()]
param(
    [System.Diagnostics.ProcessStartInfo] $Processo,

    [switch] $SemInternet
)
$ErrorActionPreference = 'Stop'

$configuracao = @{
    ASPNETCORE_ENVIRONMENT = 'Production'
    DOTNET_ENVIRONMENT = 'Production'
    IA__Enabled = 'false'
    Foundry__Enabled = 'false'
    ConnectionStrings__DefaultConnection = 'Server=(localdb)\IlumineEducaDemo;Database=IlumineEduca_Demo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=15'
    Cors__AllowedOrigins = 'http://localhost:3000'
    Jwt__Key = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    TermosDeUso__Versao = '1.00'
    TermosDeUso__Validade = [DateTime]::UtcNow.AddYears(1).ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    DOTNET_CLI_TELEMETRY_OPTOUT = '1'
}
if ($SemInternet) {
    # Clientes HTTP do .NET encaminham destinos externos para uma porta local sem serviço.
    foreach ($nome in 'HTTP_PROXY', 'HTTPS_PROXY', 'ALL_PROXY') {
        $configuracao[$nome] = 'http://127.0.0.1:1'
    }
    $configuracao['NO_PROXY'] = 'localhost,127.0.0.1,::1'
}

foreach ($item in $configuracao.GetEnumerator()) {
    if ($null -eq $Processo) {
        Set-Item -LiteralPath "Env:$($item.Key)" -Value $item.Value
    } else {
        $Processo.Environment[$item.Key] = $item.Value
    }
}
if ($null -eq $Processo) {
    Write-Host 'Variáveis da demonstração configuradas na sessão atual do PowerShell.'
}
