# Checks the messages between the app and its two web pages in headless Edge. Run from the project folder.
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

$stub = @"
<script>
let receive,ops=[]
window.chrome=window.chrome||{}
window.chrome.webview={addEventListener:(k,fn)=>receive=fn,postMessage:m=>ops.push(m)}
</script>
"@
$settings=[regex]::Match((Get-Content src/Tuning/Settings.cs -Raw -Encoding utf8),'settingNames =\s*\{([^}]*)\}').Groups[1].Value
$labels=[regex]::Matches($settings,'"([^"]+)"') | ForEach-Object {$_.Groups[1].Value} | ConvertTo-Json -Compress
$check = @"
<script>
const setup=Array(37).fill(null);setup[35]="20";setup[34]='65'
const auto=setup.slice();auto[34]='62'
const sample={init:true,keys:$labels,values:setup,drive:'RWD',frames:610,finished:true,proposal:{values:auto,changes:1,cards:[{title:'Power oversteer · exit',why:'3 events, 1.8 s',setting:'Rear accel %',from:'65',to:'62',change:'-3 points',field:34,reason:'Try less acceleration lock. Repeat the exit with steady throttle and check for inside-wheel spin.'}],notes:[]}}
sample.checklist={cards:sample.proposal.cards,chosen:[]}
receive({data:sample})
if(document.querySelectorAll('nav button').length!==9)throw Error('Missing tabs')
document.querySelectorAll('nav button')[8].click()
if(document.getElementById('v34').value!=='65'||document.getElementById('v32'))throw Error('Drive filtering')
document.querySelector('.fix input').click()
if(JSON.parse(ops.pop()).cmd!=='check')throw Error('Checkbox')
document.getElementById('use').click()
const applied=JSON.parse(ops.pop())
if(applied.cmd!=='apply'||applied.ids!=='[34]')throw Error('Partial save failed')
sample.checklist={cards:[{field:1,title:'Tire slip',to:'',from:'30'}],chosen:[]}
receive({data:sample})
if(document.querySelector('.fix')||!document.getElementById('use').hidden)throw Error('False adjustment')
setup[6]='1.31';setup[7]='1.02';setup[8]='0.81'
sample.checklist.cards.unshift({field:7,title:'Both rear tires spun in gear 5',from:'1.02',to:'0.99',setting:'Gear 5',why:'4 of 8 sampled readings across 2 separate bursts.',reason:'Repeat three pulls.'})
receive({data:sample})
if(!document.querySelector('.numbers')||document.getElementById('v7').value!=='1.02')throw Error('Missing target')
const get=id=>document.getElementById(id)
get('addReport').click()
const report=JSON.parse(ops.pop())
if(report.cmd!=='reports'||!JSON.parse(report.items)[0].text.includes('back slides'))throw Error('Missing report')
setup[2]='4.00'
sample.reports=JSON.parse(report.items)
receive({data:sample})
if(!get('reportList').textContent.includes('Rear accel'))throw Error('Report did not reload')
function input(id,n){get(id).value=n;get(id).dispatchEvent(new Event('input'))}
input('actualSpeed',240);input('goalSpeed',300)
get('applyGear').click()
if(get('v2').value!=='3.20')throw Error('Final drive conversion failed')
get('gearField').value=7;get('gearField').onchange()
input('actualSpeed',150);input('goalSpeed',200)
if(!get('applyGear').disabled)throw Error('Skipped gear overlap')
input('goalSpeed',160)
if(get('applyGear').disabled||!get('gearResult').textContent.includes('0.96'))throw Error('Individual gear ratio failed')
get('v7').parentNode.querySelector('button').click()
if(!get('applyGear').disabled)throw Error('Locked gear changed')
get('v7').parentNode.querySelector('button').click()
get('speedUnit').value='mph';get('speedUnit').onchange()
if(!get('gearResult').textContent.includes('0.96'))throw Error('Unit conversion failed')
get('speedUnit').value='km/h';get('speedUnit').onchange()
if(get('actualSpeed').value!=='150'||get('goalSpeed').value!=='160')throw Error('Unit drift');get('feedback').textContent='Simulated road test';document.title='TUNE_PASS'
</script>
"@
$page=(Get-Content web/Tune.html -Raw -Encoding utf8).Replace('<script>',"$stub<script>").Replace('</html>',"$check</html>")
$page | Set-Content -Encoding utf8 bridge-check.html
$out=& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --dump-dom $url 2>$null | Out-String
if(!($out -match '<title>TUNE_PASS</title>')){throw 'Tune editor test failed'}

& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --window-size=1100,660 "--screenshot=$PWD\preview-editor.png" $url 2>$null | Out-Null

$page.Replace("document.title='TUNE_PASS'","document.title='TUNE_PASS';get('reports').open=true") | Set-Content -Encoding utf8 bridge-check.html
& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless --disable-gpu --no-first-run "--user-data-dir=$env:RUNNER_TEMP\test-edge" --window-size=1100,760 "--screenshot=$PWD\preview-reports.png" $url 2>$null | Out-Null
