param(
    [string]$ApiBase = 'https://www.hagigabestyle.co.il/api',
    [int]$CategoryId = 17,
    [string]$OutDir = '.\restore-images'
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$categories = Invoke-RestMethod -Uri "$ApiBase/categories"
$category = $categories | Where-Object { $_.id -eq $CategoryId } | Select-Object -First 1
$products = Invoke-RestMethod -Uri "$ApiBase/products?categoryId=$CategoryId"

$rows = New-Object System.Collections.Generic.List[object]

if ($category -and $category.imageUrl -like '/images/uploads/*') {
    $fileName = Split-Path $category.imageUrl -Leaf
    $rows.Add([pscustomobject]@{
            Kind       = 'category'
            Id         = $category.id
            NameHe     = $category.nameHe
            Barcode    = ''
            ImageUrl   = $category.imageUrl
            FileName   = $fileName
            AltNames   = "$($category.id).jpg,$($category.id).jpeg,$($category.id).png"
        })
}

foreach ($p in $products) {
    if ($p.imageUrl -notlike '/images/uploads/*') { continue }
    $fileName = Split-Path $p.imageUrl -Leaf
    $rows.Add([pscustomobject]@{
            Kind       = 'product'
            Id         = $p.id
            NameHe     = $p.nameHe
            Barcode    = $p.barcode
            ImageUrl   = $p.imageUrl
            FileName   = $fileName
            AltNames   = "$($p.id).jpg,$($p.id).jpeg,$($p.id).png,$($p.barcode).jpg"
        })
}

$csvPath = Join-Path $OutDir 'manifest.csv'
$rows | Export-Csv -Path $csvPath -NoTypeInformation -Encoding UTF8

$namesPath = Join-Path $OutDir 'required-filenames.txt'
$rows.FileName | Sort-Object -Unique | Set-Content -Path $namesPath -Encoding UTF8

Write-Host "Exported $($rows.Count) rows to $csvPath"
Write-Host "Put image files in: $((Resolve-Path $OutDir).Path)"
Write-Host "Each file should be named FileName from manifest (or Id/Barcode — see AltNames column)."
Write-Host "Then run: .\scripts\restore-admin-images.ps1 -Folder '$OutDir'"