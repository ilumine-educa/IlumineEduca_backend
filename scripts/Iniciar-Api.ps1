#Requires -Version 7.4
[CmdletBinding(DefaultParameterSetName = 'Compilar')]
param(
    [Parameter(ParameterSetName = 'Compilar')]
    [switch] $Restaurar,

    [Parameter(ParameterSetName = 'SemCompilar')]
    [switch] $SemCompilar,

    [ValidateRange(0, 65535)]
    [int] $Porta = 7226,

    [switch] $EmSegundoPlano,

    [switch] $SemInternet
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$repositorio = Split-Path -Parent $PSScriptRoot
$projeto = Join-Path $repositorio 'IlumineEduca_backend.csproj'
if ($Restaurar) {
    & dotnet restore $projeto | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Falha na restauração dos pacotes do backend.' }
}
if (-not $SemCompilar) {
    & dotnet build $projeto --no-restore -c Release | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação. Na primeira execução, use -Restaurar.' }
}

$dll = Join-Path $repositorio 'bin/Release/net10.0/IlumineEduca_backend.dll'
if (-not (Test-Path -LiteralPath $dll)) { throw 'Compile a API antes de usar -SemCompilar.' }

$inicio = [System.Diagnostics.ProcessStartInfo]::new()
$inicio.FileName = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
$inicio.WorkingDirectory = $repositorio
$inicio.UseShellExecute = $false
$inicio.CreateNoWindow = $EmSegundoPlano.IsPresent
$inicio.RedirectStandardOutput = $EmSegundoPlano.IsPresent
$inicio.RedirectStandardError = $EmSegundoPlano.IsPresent
& (Join-Path $PSScriptRoot 'Configurar-Ambiente.ps1') -Processo $inicio -SemInternet:$SemInternet

# A linha de comando fixa o destino local mesmo se houver configurações herdadas.
$endereco = if ($Porta -eq 0) { 'https://127.0.0.1:0' } else { "https://localhost:$Porta" }
foreach ($argumento in @(
    $dll, "--urls=$endereco", '--environment=Production',
    "--ConnectionStrings:DefaultConnection=$($inicio.Environment['ConnectionStrings__DefaultConnection'])",
    "--Cors:AllowedOrigins=$($inicio.Environment['Cors__AllowedOrigins'])",
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information'
)) {
    $inicio.ArgumentList.Add($argumento)
}

$processo = [System.Diagnostics.Process]::Start($inicio)
if ($EmSegundoPlano) { return $processo }
try {
    $processo.WaitForExit()
    if ($processo.ExitCode -ne 0) { throw "A API encerrou com o código $($processo.ExitCode)." }
} finally {
    if (-not $processo.HasExited) {
        $processo.Kill($true)
        $processo.WaitForExit()
    }
    $processo.Dispose()
}
