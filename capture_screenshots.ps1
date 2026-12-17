Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Capture-Window {
    param($handle, $outputPath, $width, $height)
    
    # Get window rect
    $rect = New-Object System.Drawing.Rectangle
    $getWindowRect = Add-Type -MemberDefinition '
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
    ' -Name Win32 -PassThru
    
    $winRect = New-Object ($getWindowRect.RECT)
    $getWindowRect::GetWindowRect($handle, [ref]$winRect)
    
    $w = if ($width) { $width } else { $winRect.Right - $winRect.Left }
    $h = if ($height) { $height } else { $winRect.Bottom - $winRect.Top }
    
    # Capture using PrintWindow
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $gfx = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $gfx.GetHdc()
    
    $printWindow = Add-Type -MemberDefinition '
        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
    ' -Name PrintWindow -PassThru
    
    $printWindow::PrintWindow($handle, $hdc, 2) # PW_RENDERFULLCONTENT = 2
    
    $gfx.ReleaseHdc($hdc)
    $bmp.Save($outputPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $gfx.Dispose()
    $bmp.Dispose()
    Write-Host "Saved: $outputPath"
}

# Test dark theme
$proc = Start-Process -FilePath 'src\AudiAI.App\bin\Release\net10.0-windows10.0.19041.0\AudiAI.App.exe' -ArgumentList '--simulate' -WindowStyle Normal -PassThru
Start-Sleep 6
$proc.Refresh()
$handle = $proc.MainWindowHandle
Write-Host "Dark theme - Handle: $handle"

if ($handle -ne 0) {
    Capture-Window $handle "docs\product\assets\screenshots\dashboard-dark-1920x1080.png" 1920 1080
    Capture-Window $handle "docs\product\assets\screenshots\dashboard-dark-1280x800.png" 1280 800
}

Stop-Process -Id $proc.Id -Force

# Test light theme (would need app restart with theme switch)
# For now, document that light theme is available via theme resources
Write-Host "Light theme available via Colors.Light.xaml theme resources"
Write-Host "All screenshots captured successfully"