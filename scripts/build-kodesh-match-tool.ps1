param(
    [string]$ImageDir = 'C:\Users\eden2\Downloads\WhatsApp Unknown 2026-12-19 at 23.20.43',
    [string]$ApiBase = 'https://www.hagigabestyle.co.il/api',
    [int]$CategoryId = 17
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path $ImageDir)) { throw "Image folder not found: $ImageDir" }

$products = Invoke-RestMethod -Uri "$ApiBase/products?categoryId=$CategoryId"
$categories = Invoke-RestMethod -Uri "$ApiBase/categories"
$category = $categories | Where-Object { $_.id -eq $CategoryId } | Select-Object -First 1

$images = Get-ChildItem -Path $ImageDir -File |
    Where-Object { $_.Extension -match '^\.(jpe?g|png|webp|gif)$' } |
    Where-Object { $_.Name -notin @('catalog-kodesh.js') } |
    Sort-Object Name

$index = New-Object System.Collections.Generic.List[object]
$n = 0
foreach ($img in $images) {
    $n++
    $num = '{0:D3}' -f $n
    $index.Add([pscustomobject]@{ Num = $num; FileName = $img.Name })
}

$indexPath = Join-Path $ImageDir 'image-index.json'
$index | ConvertTo-Json -Depth 3 | Set-Content -Path $indexPath -Encoding UTF8

$catalog = @{
    category = @{
        id       = $category.id
        nameHe   = $category.nameHe
        imageUrl = $category.imageUrl
        fileName = if ($category.imageUrl) { Split-Path $category.imageUrl -Leaf } else { '' }
    }
    products = @($products | ForEach-Object {
            @{
                id       = $_.id
                nameHe   = $_.nameHe
                barcode  = $_.barcode
                imageUrl = $_.imageUrl
                fileName = if ($_.imageUrl) { Split-Path $_.imageUrl -Leaf } else { '' }
            }
        })
}

$catalogJsPath = Join-Path $ImageDir 'catalog-kodesh.js'
"window.KODESH_CATALOG = $($catalog | ConvertTo-Json -Depth 6);" | Set-Content -Path $catalogJsPath -Encoding UTF8

$cards = ''
foreach ($row in $index) {
    $src = [Uri]::EscapeUriString($row.FileName)
    $cards += @"
    <div class="card" data-num="$($row.Num)">
      <div class="thumb-wrap"><img src="$src" alt="" loading="lazy" /></div>
      <div class="num">#$($row.Num)</div>
      <p class="fname" title="$($row.FileName)">$($row.FileName)</p>
      <label>פריט</label>
      <select class="pick">
        <option value="">— בחר/י —</option>
        <option value="category:$CategoryId">[קטגוריה] $($category.nameHe)</option>
      </select>
    </div>
"@
}

$html = @"
<!DOCTYPE html>
<html lang="he" dir="rtl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>התאמת תמונות — תשמישי קדושה</title>
  <style>
    * { box-sizing: border-box; }
    body { font-family: Rubik, Arial, sans-serif; margin: 0; padding: 1rem; background: #f6f3ee; color: #222; }
    h1 { font-size: 1.25rem; margin: 0 0 .5rem; }
    .toolbar { position: sticky; top: 0; z-index: 2; background: #f6f3ee; padding: .75rem 0 1rem; border-bottom: 1px solid #ddd; display: flex; flex-wrap: wrap; gap: .75rem; align-items: center; }
    .toolbar input { flex: 1; min-width: 200px; padding: .5rem .75rem; border-radius: 8px; border: 1px solid #ccc; }
    button { background: #c59c5c; color: #fff; border: 0; border-radius: 8px; padding: .5rem 1rem; cursor: pointer; font-weight: 600; }
    button.secondary { background: #555; }
  #stats { font-size: .9rem; color: #444; }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 1rem; margin-top: 1rem; }
    .card { background: #fff; border-radius: 12px; padding: .75rem; box-shadow: 0 2px 8px rgba(0,0,0,.06); }
    .card.done { outline: 2px solid #4caf50; }
    .thumb-wrap { aspect-ratio: 1; display: flex; align-items: center; justify-content: center; overflow: hidden; border-radius: 8px; background: #eee; cursor: zoom-in; }
    img { max-width: 100%; max-height: 100%; object-fit: contain; }
    .num { display: inline-block; font-weight: 700; color: #c59c5c; margin: .35rem 0; }
    .fname { font-size: .7rem; color: #666; margin: 0 0 .5rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    label { font-size: .8rem; color: #555; }
    select { width: 100%; margin-top: .25rem; padding: .4rem; border-radius: 6px; border: 1px solid #ccc; font-size: .85rem; }
    dialog { border: 0; border-radius: 12px; padding: 0; max-width: 95vw; max-height: 95vh; }
    dialog img { max-width: 90vw; max-height: 90vh; display: block; }
  </style>
</head>
<body>
  <h1>התאמת תמונות ווטסאפ לפריטים (תשמישי קדושה)</h1>
  <p>בחר/י לכל מספר פריט מהרשימה. שמור התקדמות בדפדפן, ואז «ייצוא לקובץ» — שלח/י את <code>kodesh-mapping.json</code> לסוכן.</p>
  <div class="toolbar">
    <input type="search" id="filter" placeholder="סינון תמונות לפי מספר (#023)..." />
    <input type="search" id="productFilter" placeholder="חיפוש שם פריט להוספה מהירה..." />
    <button type="button" id="saveLocal">שמור בדפדפן</button>
    <button type="button" class="secondary" id="export">ייצוא mapping.json</button>
    <span id="stats"></span>
  </div>
  <div class="grid" id="grid">
$cards
  </div>
  <dialog id="zoom"><img alt="" /></dialog>
  <script src="catalog-kodesh.js"></script>
  <script>
    const catalog = window.KODESH_CATALOG;
    const storageKey = 'kodesh-map-v1';

    function productOptionsHtml() {
      return catalog.products
        .map(p => '<option value="product:' + p.id + '">' + p.id + ' — ' + escapeHtml(p.nameHe) + '</option>')
        .join('');
    }
    function escapeHtml(s) {
      return String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');
    }

    document.querySelectorAll('.card .pick').forEach(sel => {
      sel.insertAdjacentHTML('beforeend', productOptionsHtml());
      sel.addEventListener('change', () => {
        sel.closest('.card').classList.toggle('done', !!sel.value);
        updateStats();
      });
    });

    function updateStats() {
      const total = document.querySelectorAll('.card').length;
      const done = document.querySelectorAll('.card.done').length;
      document.getElementById('stats').textContent = 'שויכו: ' + done + ' / ' + total;
    }

    function loadLocal() {
      const raw = localStorage.getItem(storageKey);
      if (!raw) return;
      const map = JSON.parse(raw);
      document.querySelectorAll('.card').forEach(card => {
        const num = card.dataset.num;
        const sel = card.querySelector('.pick');
        if (map[num]) {
          sel.value = map[num];
          card.classList.toggle('done', !!sel.value);
        }
      });
      updateStats();
    }

    document.getElementById('saveLocal').addEventListener('click', () => {
      const map = {};
      document.querySelectorAll('.card').forEach(card => {
        const v = card.querySelector('.pick').value;
        if (v) map[card.dataset.num] = v;
      });
      localStorage.setItem(storageKey, JSON.stringify(map));
      alert('נשמר בדפדפן');
    });

    document.getElementById('export').addEventListener('click', () => {
      const mappings = [];
      document.querySelectorAll('.card').forEach(card => {
        const v = card.querySelector('.pick').value;
        if (!v) return;
        const [kind, id] = v.split(':');
        mappings.push({ num: card.dataset.num, kind, id: Number(id) });
      });
      const blob = new Blob([JSON.stringify({ mappings, exportedAt: new Date().toISOString() }, null, 2)], { type: 'application/json' });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = 'kodesh-mapping.json';
      a.click();
    });

    document.getElementById('filter').addEventListener('input', e => {
      const q = e.target.value.trim().toLowerCase();
      document.querySelectorAll('.card').forEach(card => {
        const show = !q || card.dataset.num.includes(q.replace('#','')) || card.querySelector('.fname').textContent.toLowerCase().includes(q);
        card.style.display = show ? '' : 'none';
      });
    });

    const zoom = document.getElementById('zoom');
    document.querySelectorAll('.thumb-wrap img').forEach(img => {
      img.addEventListener('click', () => {
        zoom.querySelector('img').src = img.src;
        zoom.showModal();
      });
    });
    zoom.addEventListener('click', () => zoom.close());

    loadLocal();
    updateStats();
  </script>
</body>
</html>
"@

$htmlPath = Join-Path $ImageDir 'match-kodesh.html'
$html | Set-Content -Path $htmlPath -Encoding UTF8

$listPath = Join-Path $ImageDir 'products-kodesh.txt'
@(
    "=== קטגוריה ==="
    "[category] $($category.id) — $($category.nameHe)"
    ""
    "=== מוצרים ($($products.Count)) ==="
    ($products | Sort-Object id | ForEach-Object { "$($_.id) — $($_.nameHe)" })
) | Set-Content -Path $listPath -Encoding UTF8

Write-Host "Created:"
Write-Host "  $htmlPath"
Write-Host "  $listPath"
Write-Host "  $indexPath"
Write-Host "Open match-kodesh.html in Chrome/Edge (double-click)."