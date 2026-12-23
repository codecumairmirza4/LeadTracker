param([switch]$DatabaseOnly)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$mysql = (Get-Command mysql.exe).Source
$server = Join-Path (Split-Path $mysql) 'mysqld.exe'
$local = Join-Path (Get-Location) '.local'
$data = Join-Path $local 'mysql'
$configPath = Join-Path $local 'connection.json'
$log = Join-Path $local 'mysql-error.log'
$init = Join-Path $local 'bootstrap.sql'
$port = 3307
New-Item -ItemType Directory -Path $local -Force | Out-Null

if (-not (Test-Path -LiteralPath $configPath)) {
    if (Test-Path -LiteralPath $data) {
        throw "An existing demo data directory needs its matching .local/connection.json."
    }
    $password = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
    $rootPassword = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
    $process = Start-Process -FilePath $server -ArgumentList @('--no-defaults','--initialize-insecure',"`"--datadir=$data`"","`"--log-error=$log`"") -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "MySQL initialization failed. See $log" }
    @"
ALTER USER 'root'@'localhost' IDENTIFIED BY '$rootPassword';
CREATE DATABASE leadtrack_demo CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
CREATE USER 'leadtrack_app'@'127.0.0.1' IDENTIFIED BY '$password';
GRANT SELECT, INSERT, UPDATE, CREATE, ALTER, INDEX, REFERENCES ON leadtrack_demo.* TO 'leadtrack_app'@'127.0.0.1';
"@ | Set-Content -LiteralPath $init -Encoding Ascii
    @{ ConnectionStrings = @{ LeadTrack = "Server=127.0.0.1;Port=$port;Database=leadtrack_demo;User ID=leadtrack_app;Password=$password;SslMode=Preferred"; }; LeadTrack = @{ SeedDemo = $true } } |
        ConvertTo-Json | Set-Content -LiteralPath $configPath -Encoding Ascii
}

function Test-DemoDatabase {
    $connection = (Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json).ConnectionStrings.LeadTrack
    $password = ([regex]::Match($connection, 'Password=([^;]+)')).Groups[1].Value
    $env:MYSQL_PWD = $password
    try {
        & $mysql --no-defaults --protocol=TCP --host=127.0.0.1 --port=$port --user=leadtrack_app --database=leadtrack_demo --connect-timeout=1 --execute='SELECT 1' 2>$null | Out-Null
        return ($LASTEXITCODE -eq 0)
    } finally {
        Remove-Item Env:MYSQL_PWD
    }
}

$ErrorActionPreference = 'Continue'
if (-not (Test-DemoDatabase)) {
    $arguments = @('--no-defaults',"`"--datadir=$data`"","`"--log-error=$log`"",'--bind-address=127.0.0.1',"--port=$port",'--mysqlx=OFF','--skip-log-bin')
    if (Test-Path -LiteralPath $init) { $arguments += "`"--init-file=$init`"" }
    $process = Start-Process -FilePath $server -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $ready = $false
    for ($attempt = 0; $attempt -lt 35; $attempt++) {
        if ($process.HasExited) { break }
        if (Test-DemoDatabase) { $ready = $true; break }
        Start-Sleep -Seconds 1
    }
    if (-not $ready) { throw "MySQL did not start on port $port. See $log" }
}
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $init) { Remove-Item -LiteralPath $init }
Write-Host "LeadTrack demo MySQL is ready on 127.0.0.1:$port."
if (-not $DatabaseOnly) {
    $env:LeadTrack__SeedDemo = 'true'
    dotnet run --launch-profile https
    exit $LASTEXITCODE
}
