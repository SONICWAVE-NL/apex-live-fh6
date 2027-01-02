# Checks the web pages in headless Edge. Run from the project folder, after build.cmd test.
$ErrorActionPreference='Stop'
$start=@'
<script>
let handler, writes=[]
window.chrome=window.chrome||{}
window.chrome.webview={
 addEventListener:(type,fn)=>handler=fn,
 postMessage:msg=>{
   if(msg==='ready')handler({data:{model:'2025 Ford Mustang GTD',drive:'RWD',identity:'CAR #4270',draft:JSON.stringify({mass:'1520',front:'54',mode:'Road'})}})
   else writes.push(JSON.parse(msg))
 }
}
</script>
'@
$end=@'
<script>
if(val('mass')!=='1520'||val('drive')!=='RWD'||val('model')!=='2025 Ford Mustang GTD')throw Error('restore')
$('front').value=53
$('front').dispatchEvent(new Event('input',{bubbles:true}))
$('save').click()
if(writes.length!==2||writes[0].save!=='draft'||writes[1].save!=='version'||JSON.parse(writes[1].inputs).front!=='53'||!writes[1].summary.includes('Camber'))throw Error('save')
document.title='BRIDGE_PASS'
</script>
'@
$page=(Get-Content web/FH6-Tuner.html -Raw -Encoding utf8).Replace('<script>',"$start<script>").Replace('</html>',"$end</html>")
$page | Set-Content -Encoding utf8 bridge-check.html
$url=([uri](Resolve-Path bridge-check.html).Path).AbsoluteUri
$out=& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --dump-dom $url 2>$null | Out-String
if(!($out -match '<title>BRIDGE_PASS</title>')){throw 'Calculator browser bridge failed'}

# Menu.html, played back with the session that the self test recorded from the real engine.
$edge="C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
function Read-Text($path){Get-Content $path -Raw -Encoding utf8}
function Write-MenuPage($setup,$after){
  $menu=Read-Text web/Menu.html
  $at=$menu.LastIndexOf('<script>')
  $session=(Read-Text menu-session.js).Replace('</','<\/')
  $page=$menu.Substring(0,$at)+"<script>$session</script><script>$setup</script><script>$(Read-Text tests/demo-host.js)</script>"+$menu.Substring($at).Replace('</body>',"$after</body>")
  $page | Set-Content -Encoding utf8 bridge-check.html
}
# Headless Edge does not redraw regularly while it dumps a page, so a timer takes over.
Write-MenuPage 'window.DEMO_START=200;window.requestAnimationFrame=f=>setTimeout(f,16)' "<script>$(Read-Text tests/menu-check.js)</script>"
$out=& $edge --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --window-size=1100,700 --virtual-time-budget=120000 --dump-dom $url 2>$null | Out-String
if(!($out -match '<title>MENU_PASS</title>')){throw "Menu check failed: $([regex]::Match($out,'<title>([^<]*)').Groups[1].Value)"}

foreach($name in 'drive','tune','track','garage'){
  Write-MenuPage "window.DEMO_START=900;window.DEMO_STILL=1;window.DEMO_PREFS={page:'$name'}" ''
  & $edge --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --window-size=1360,880 --virtual-time-budget=3000 "--screenshot=$PWD\preview-$name.png" $url 2>$null | Out-Null
}
