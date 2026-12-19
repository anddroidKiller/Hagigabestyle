param(
    [string]$ApiBase = 'https://www.hagigabestyle.co.il/api',
    [string]$Folder = '.\restore-images',
    [string]$Username,
    [string]$Password
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Folder)) {
    throw "Folder not found: $Folder"
}

$manifestPath = Join-Path $Folder 'manifest.csv'
if (-not (Test-Path $manifestPath)) {
    throw "Run export-image-manifest.ps1 first (missing manifest.csv)."
}

if (-not $Username) { $Username = Read-Host 'Admin username' }
if (-not $Password) {
    $secure = Read-Host 'Admin password' -AsSecureString
    $Password = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}

$loginBody = @{ username = $Username; password = $Password } | ConvertTo-Json
$login = Invoke-RestMethod -Method Post -Uri "$ApiBase/admin/login" -Body $loginBody -ContentType 'application/json; charset=utf-8'
$token = $login.token
if (-not $token) { throw 'Login failed (no token).' }

$manifest = Import-Csv $manifestPath
$staging = Join-Path $Folder '_staging'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Path $staging | Out-Null

$allFiles = Get-ChildItem -Path $Folder -File | Where-Object { $_.Name -notin @('manifest.csv', 'required-filenames.txt') }
$matched = 0

foreach ($row in $manifest) {
    $target = $row.FileName
  $source = $allFiles | Where-Object { $_.Name -ieq $target } | Select-Object -First 1
    if (-not $source) {
        foreach ($alt in ($row.AltNames -split ',')) {
            $alt = $alt.Trim()
            if (-not $alt) { continue }
            $source = $allFiles | Where-Object { $_.Name -ieq $alt } | Select-Object -First 1
            if ($source) { break }
        }
    }

    if ($source) {
        Copy-Item -LiteralPath $source.FullName -Destination (Join-Path $staging $target) -Force
        $matched++
        Write-Host "OK $($row.Kind) $($row.Id): $($source.Name) -> $target"
    }
    else {
        Write-Host "SKIP $($row.Kind) $($row.Id) $($row.NameHe) (no file for $target)"
    }
}

$toUpload = Get-ChildItem -Path $staging -File
if ($toUpload.Count -eq 0) {
    throw 'No files matched manifest. Rename photos to FileName or Id/Barcode from manifest.csv.'
}

Write-Host "Uploading $($toUpload.Count) files..."

$curlArgs = @(
    '-sS', '-X', 'POST',
    '-H', "Authorization: Bearer $token",
    "$ApiBase/admin/images/restore"
)
foreach ($f in $toUpload) {
    $curlArgs += '-F'
    $curlArgs += "files=@$($f.FullName);filename=$($f.Name)"
}

$responseJson = & curl.exe @curlArgs
$result = $responseJson | ConvertFrom-Json
Write-Host "Restored: $($result.restoredCount), skipped: $($result.skippedCount)"
if ($result.skippedCount -gt 0) {
    Write-Host 'Skipped:'
    $result.skippedFiles | ForEach-Object { Write-Host "  $_" }
}

Remove-Item $staging -Recurse -Force
Write-Host 'Done. Refresh the site — links are already in the database.'