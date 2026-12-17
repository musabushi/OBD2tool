foreach ($f in Get-ChildItem 'C:\Users\Musa_\Desktop\AI OBD2\tools\LaunchHardwareTest\*.ps1') {
    try {
        $null = [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$null)
        Write-Host "OK: $($f.Name)"
    } catch {
        Write-Host "ERROR: $($f.Name) - $($_.Exception.Message)"
    }
}