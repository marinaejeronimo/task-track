# Sets up and starts TaskTrack: database, both APIs and the page.
# Safe to run again: it never replaces an existing .env file or an existing secret.

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

$identityProject = 'src/TaskTrack.Identity.Api'
$tasksProject = 'src/TaskTrack.Tasks.Api'
$webFolder = Join-Path $PSScriptRoot 'frontend/tasktrack-web'
$identityPort = 5001
$tasksPort = 5002
$webPort = 4200
$databasePort = 1433

function Write-Step([string] $message) {
    Write-Host "`n==> $message" -ForegroundColor Cyan
}

function Stop-Setup([string] $message) {
    Write-Host "`n$message" -ForegroundColor Red
    exit 1
}

function Assert-LastCommand([string] $message) {
    if ($LASTEXITCODE -ne 0) { Stop-Setup $message }
}

function Test-Command([string] $name) {
    $null -ne (Get-Command $name -ErrorAction SilentlyContinue)
}

function Test-NodeVersion {
    $version = [version]((node --version) -replace '^v', '' -replace '-.*$', '')
    ($version.Major -eq 22 -and $version -ge [version]'22.22.3') -or
    ($version.Major -eq 24 -and $version -ge [version]'24.15.0') -or
    ($version.Major -ge 26)
}

function New-RandomBytes([int] $count) {
    $bytes = New-Object byte[] $count
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    $generator.GetBytes($bytes)
    $generator.Dispose()
    , $bytes
}

function Get-Secret([string] $name) {
    $prefix = "$name = "
    $line = dotnet user-secrets list --project $identityProject |
        Where-Object { $_.StartsWith($prefix) } |
        Select-Object -First 1
    if ($line) { $line.Substring($prefix.Length) }
}

function Set-Secret([string] $name, [string] $value) {
    dotnet user-secrets set $name $value --project $identityProject | Out-Null
    Assert-LastCommand "Could not save the secret '$name'."
}

function Start-Window([string] $title, [string] $folder, [string] $command) {
    $script = "`$Host.UI.RawUI.WindowTitle = '$title'; $command"
    Start-Process powershell -WorkingDirectory $folder -ArgumentList '-NoExit', '-NoProfile', '-Command', $script
}

function Wait-Api([string] $name, [int] $port) {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            Invoke-WebRequest "http://localhost:$port/api/health" -UseBasicParsing -TimeoutSec 5 | Out-Null
            return
        }
        catch { Start-Sleep -Seconds 1 }
    }
    Stop-Setup "$name did not start. Its window shows the reason."
}

Write-Step 'Checking what is installed'
if (-not (Test-Command dotnet)) { Stop-Setup '.NET SDK 10 is missing: https://dotnet.microsoft.com/download' }
cmd /c 'dotnet --version >nul 2>&1'
Assert-LastCommand '.NET SDK 10.0.404 or later is missing: https://dotnet.microsoft.com/download'
if (-not (Test-Command node)) { Stop-Setup 'Node.js is missing: https://nodejs.org' }
if (-not (Test-NodeVersion)) { Stop-Setup "Node.js $(node --version) is not supported. Use 22.22.3+, 24.15+ or 26+: https://nodejs.org" }
if (-not (Test-Command docker)) { Stop-Setup 'Docker Desktop is missing: https://www.docker.com/products/docker-desktop' }
cmd /c 'docker info >nul 2>&1'
Assert-LastCommand 'Docker is not running. Open Docker Desktop, wait until it is ready and try again.'

$usedPorts = Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue |
    Where-Object { $_.LocalPort -in $identityPort, $tasksPort, $webPort } |
    Select-Object -ExpandProperty LocalPort -Unique
if ($usedPorts) { Stop-Setup "Already in use: port $($usedPorts -join ', '). Is TaskTrack already running? Close it and try again." }

Write-Step 'Preparing the database password'
$connectionString = Get-Secret 'ConnectionStrings:TaskTrack'
if (Test-Path .env) {
    Write-Host 'Using the existing .env file.'
}
else {
    # A new copy of the repository must use the password that was saved before.
    if ($connectionString -match 'Password=([^;]+)') { $password = $Matches[1] }
    else { $password = 'Tt1-' + [BitConverter]::ToString((New-RandomBytes 16)).Replace('-', '').ToLowerInvariant() }
    Set-Content .env "MSSQL_SA_PASSWORD=$password" -Encoding Ascii
    Write-Host 'Created the .env file.'
}

Write-Step 'Starting the database (the first time downloads SQL Server and can take a few minutes)'
docker compose up -d --wait
Assert-LastCommand "The database did not start. Docker shows the reason above. The usual ones: no internet to download SQL Server, or port $databasePort already in use."

Write-Step 'Preparing the secrets'
if ($connectionString) {
    Write-Host 'Using the existing connection string.'
}
else {
    $password = (Select-String '^MSSQL_SA_PASSWORD=(.+)$' .env).Matches[0].Groups[1].Value
    Set-Secret 'ConnectionStrings:TaskTrack' "Server=127.0.0.1,$databasePort;Database=TaskTrack;User Id=sa;Password=$password;TrustServerCertificate=true"
    Write-Host 'Saved the connection string.'
}
if (Get-Secret 'Jwt:Key') {
    Write-Host 'Using the existing JWT key.'
}
else {
    Set-Secret 'Jwt:Key' ([Convert]::ToBase64String((New-RandomBytes 48)))
    Write-Host 'Created the JWT key.'
}

Write-Step 'Building the APIs'
foreach ($project in $identityProject, $tasksProject) {
    dotnet build $project --nologo --verbosity quiet
    Assert-LastCommand "$project did not build."
}

if (-not (Test-Path (Join-Path $webFolder 'node_modules'))) {
    Write-Step 'Installing the page packages'
    Push-Location -LiteralPath $webFolder
    npm.cmd ci --no-audit --no-fund
    $installed = $LASTEXITCODE -eq 0
    Pop-Location
    if (-not $installed) { Stop-Setup 'The page packages were not installed.' }
}

Write-Step 'Starting both APIs and the page'
Start-Window 'TaskTrack Identity API' $PSScriptRoot "dotnet run --no-build --project $identityProject"
Start-Window 'TaskTrack Tasks API' $PSScriptRoot "dotnet run --no-build --project $tasksProject"
Wait-Api 'The Identity API' $identityPort
Wait-Api 'The Tasks API' $tasksPort
Start-Window 'TaskTrack page' $webFolder "`$env:NG_CLI_ANALYTICS = 'false'; npm.cmd start -- --open"

Write-Host "`nTaskTrack is starting. The browser opens by itself at http://localhost:$webPort" -ForegroundColor Green
Write-Host 'Log in with demo@tasktrack.dev / Demo@123'
Write-Host 'To stop: close the three new windows, then run: docker compose stop'
