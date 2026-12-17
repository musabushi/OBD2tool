$proc = Start-Process -FilePath 'src\AudiAI.App\bin\Release\net10.0-windows10.0.19041.0\AudiAI.App.exe' -ArgumentList '--simulate' -WindowStyle Normal -PassThru
Start-Sleep 8
$proc.Refresh()
Write-Host "Process ID: $($proc.Id)"
Write-Host "HasExited: $($proc.HasExited)"
Write-Host "MainWindowHandle: $($proc.MainWindowHandle)"
Write-Host "MainWindowTitle: $($proc.MainWindowTitle)"
if (-not $proc.HasExited) {
    Stop-Process -Id $proc.Id -Force
}
Write-Host 'App check complete'