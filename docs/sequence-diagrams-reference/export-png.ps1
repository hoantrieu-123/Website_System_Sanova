param([string[]]$Codes = @(), [string]$TaskRoot = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$taskRoot = $TaskRoot
$edgeExe = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
if (-not (Test-Path -LiteralPath $edgeExe)) { throw 'Không tìm thấy Edge để xuất PNG.' }
$manifest = Get-Content -LiteralPath (Join-Path $taskRoot 'manifest.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$runId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$renderTemp = Join-Path $env:TEMP ('sanova-reference-' + $runId)
New-Item -ItemType Directory -Path $renderTemp -Force | Out-Null
foreach ($diagram in $manifest) {
    if ($Codes.Count -gt 0 -and $diagram.code -notin $Codes) { continue }
    $svgPath = Join-Path $taskRoot ('svg\' + $diagram.id + '.svg')
    $pngPath = Join-Path $taskRoot ('png\' + $diagram.id + '.png')
    $profile = Join-Path $renderTemp $diagram.id
    $edgeArgs = @('--headless', '--no-sandbox', '--disable-gpu', '--disable-software-rasterizer', '--disable-background-networking', '--disable-extensions', '--no-first-run', '--no-default-browser-check', '--hide-scrollbars', '--force-device-scale-factor=1', ('--window-size=' + $diagram.width + ',' + $diagram.height), ('--user-data-dir=' + $profile), ('--screenshot=' + $pngPath), ([Uri]$svgPath).AbsoluteUri)
    $logPath = Join-Path $renderTemp ($diagram.id + '.log')
    $startedAt = [DateTime]::UtcNow
    $renderProcess = Start-Process -FilePath $edgeExe -ArgumentList $edgeArgs -WindowStyle Hidden -PassThru -RedirectStandardError $logPath
    try {
        $deadline = [DateTime]::UtcNow.AddSeconds(30)
        $rendered = $false
        while ([DateTime]::UtcNow -lt $deadline) {
            if (Test-Path -LiteralPath $pngPath) {
                $shot = Get-Item -LiteralPath $pngPath
                if ($shot.Length -gt 10000 -and $shot.LastWriteTimeUtc -ge $startedAt.AddSeconds(-1)) { $rendered = $true; break }
            }
            Start-Sleep -Milliseconds 250
        }
        if (-not $rendered) { throw ('PNG render failed for ' + $diagram.code + '. Log: ' + $logPath) }
        Start-Sleep -Milliseconds 350
        Write-Output ($diagram.code + ' PNG ' + $diagram.width + 'x' + $diagram.height)
    } finally {
        # Chỉ đóng đúng tiến trình headless được script này khởi chạy.
        if (-not $renderProcess.HasExited) { Stop-Process -Id $renderProcess.Id -ErrorAction SilentlyContinue }
        $renderProcess.Dispose()
    }
}
