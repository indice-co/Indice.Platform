# Waits until the LocalDB instance accepts connections, so the first SQL Server tests don't hit a cold-start handshake timeout.
# Runs under Windows PowerShell, where System.Data.SqlClient (with LocalDB support) is available out of the box.
param(
    [string]$Instance = 'MSSQLLocalDB',
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$stopwatch = [Diagnostics.Stopwatch]::StartNew()

# No-op when the background start already finished; otherwise creates/starts the instance and waits for it.
sqllocaldb start $Instance | Out-Host

while ($true) {
    $connection = New-Object System.Data.SqlClient.SqlConnection "Server=(localdb)\$Instance;Database=master;Integrated Security=True;Connect Timeout=30"
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = 'SELECT @@VERSION'
        Write-Host "LocalDB '$Instance' is ready after $([int]$stopwatch.Elapsed.TotalSeconds)s: $(($command.ExecuteScalar() -split "`n")[0])"
        break
    } catch {
        if ((Get-Date) -gt $deadline) {
            throw "LocalDB '$Instance' was not ready within $TimeoutSeconds seconds: $($_.Exception.Message)"
        }
        Write-Host "Waiting for LocalDB '$Instance': $($_.Exception.Message)"
        Start-Sleep -Seconds 2
    } finally {
        $connection.Dispose()
    }
}
