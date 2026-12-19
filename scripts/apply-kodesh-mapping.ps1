param(
    [string]$ImageDir = 'C:\Users\eden2\Downloads\WhatsApp Unknown 2026-12-19 at 23.20.43',
    [string]$MappingFile = '',
    [string]$OutDir = '.\restore-images',
    [string]$ApiBase = 'https://www.hagigabestyle.co.il/api',
    [int]$CategoryId = 17
)

$ErrorActionPreference = 'Stop'

if (-not $MappingFile) {
    $MappingFile = Join-Path $ImageDir 'kodesh-mapping.json'
}
if (-not (Test-Path $MappingFile)) { throw "Missing mapping: $MappingFile" }

$indexPath = Join-Path $ImageDir 'image-index.json'
if (-not (Test-Path $indexPath)) {
    & "$PSScriptRoot\build-kodesh-match-tool.ps1" -ImageDir $ImageDir | Out-Null
}
$index = Get-Content $indexPath -Raw | ConvertFrom-Json

$mapping = Get-Content $MappingFile -Raw | ConvertFrom-Json
$products = Invoke-RestMethod -Uri "$ApiBase/products?categoryId=$CategoryId"
$categories = Invoke-RestMethod -Uri "$ApiBase/categories"
$category = $categories | Where-Object { $_.id -eq $CategoryId } | Select-Object -First 1

$idToFile = @{}
foreach ($p in $products) {
    if ($p.imageUrl -like '/images/uploads/*') {
        $idToFile["product:$($p.id)"] = Split-Path $p.imageUrl -Leaf
    }
}
if ($category.imageUrl -like '/images/uploads/*') {
    $idToFile["category:$CategoryId"] = Split-Path $category.imageUrl -Leaf
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$indexByNum = @{}
foreach ($row in $index) { $indexByNum[$row.Num] = $row.FileName }

$copied = 0
foreach ($m in $mapping.mappings) {
    $key = "$($m.kind):$($m.id)"
    if (-not $idToFile.ContainsKey($key)) {
        Write-Warning "No server filename for $key"
        continue
    }
    $srcName = $indexByNum[$m.num]
    if (-not $srcName) {
        Write-Warning "Unknown image num $($m.num)"
        continue
    }
    $src = Join-Path $ImageDir $srcName
    if (-not (Test-Path $src)) {
        Write-Warning "Missing file: $srcName"
        continue
    }
    $destName = $idToFile[$key]
    Copy-Item -LiteralPath $src -Destination (Join-Path $OutDir $destName) -Force
    Write-Host "$($m.num) -> $destName ($key)"
    $copied++
}

& "$PSScriptRoot\export-image-manifest.ps1" -CategoryId $CategoryId -OutDir $OutDir | Out-Null
Write-Host "Copied $copied files to $OutDir. Run restore-admin-images.ps1 to upload."