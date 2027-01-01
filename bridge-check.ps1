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
$page=(Get-Content FH6-Tuner.html -Raw).Replace('<script>',"$start<script>").Replace('</html>',"$end</html>")
$page | Set-Content -Encoding utf8 bridge-check.html
$url=([uri](Resolve-Path bridge-check.html).Path).AbsoluteUri
$out=& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --dump-dom $url 2>$null | Out-String
if(!($out -match '<title>BRIDGE_PASS</title>')){throw 'Calculator browser bridge failed'}

