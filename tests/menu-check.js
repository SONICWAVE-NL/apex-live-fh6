// Clicks through Menu.html with the recorded session (see demo-host.js). The page title becomes MENU_PASS,
// or the first failure.
;(async () => {
  const wait = (ms = 40) => new Promise((r) => setTimeout(r, ms))
  const q = (s) => document.querySelector(s), all = (s) => [...document.querySelectorAll(s)]
  const last = (cmd) => SENT.filter((m) => m.cmd === cmd).at(-1)
  const ok = (name, test) => { if (!test) throw Error(name) }
  // For anything that appears after a redraw or a reply from the host.
  const until = async (name, test) => { for (let i = 0; i < 100; i++) { if (test()) return; await wait(50) } throw Error(name) }
  const confirmDialog = async () => { await until('dialog', () => q('#ask').open); q('#ask .main').click() }
  const press = (key, target = document.body) => target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }))
  const button = (text, root = document) => [...root.querySelectorAll('button')].find((b) => b.textContent.includes(text))
  const type = (id, v) => { const i = q('#' + id); i.focus(); i.value = v; i.dispatchEvent(new Event('input', { bubbles: true })) }
  let failed = ''
  addEventListener('error', (e) => (failed ||= e.message))
  try {
    await wait(200)
    for (const [key, page] of [['1', 'drive'], ['2', 'tune'], ['3', 'track'], ['4', 'garage'], ['s', 'tune'], ['g', 'garage']]) { press(key); ok('key ' + key, !q('#' + page).hidden && all('main > section:not([hidden])').length === 1) }
    press('s'); ok('header stays', q('#speed b').textContent !== '–' && q('#who h1').textContent.includes('Mustang'))
    press('t'); ok('on top', last('top'))

    // Setup sheet
    ok('rear wheel drive hides front diff', q('#v34') && !q('#v32') && !q('#v36') && all('#sheet .field').length === 34)
    type('v34', '64'); press('1', q('#v34')); ok('typing does not switch pages', !q('#tune').hidden)
    ok('draft saved', JSON.parse(last('draft').values)[34] === '64' && !q('#discard').disabled)
    q('#pressureUnit [data-v=bar]').click(); ok('bar shown', q('#v0').value === '1.93')
    ok('bar does not change the value', JSON.parse(last('draft').values)[0] === '28')
    type('v0', '2,0'); ok('comma and bar', Math.abs(JSON.parse(last('draft').values)[0] - 29.0075) < .001)
    q('#pressureUnit [data-v=psi]').click()
    type('v18', 'abc'); const saves = SENT.filter((m) => m.cmd === 'save').length
    q('#save').click(); ok('bad number is not saved', SENT.filter((m) => m.cmd === 'save').length === saves); type('v18', '26.5')
    type('v19', '29'); button('+', q('#v19').parentNode).click(); ok('stepper', q('#v19').value === '29.1')
    q('#v19').parentNode.querySelector('.lock').click(); ok('lock', JSON.parse(last('draft').locks)[19] === true)
    q('#discard').click(); await confirmDialog(); await until('undo', () => last('discard') && q('#v34').value === '65' && q('#discard').disabled)

    // Gear ratio calculator
    button('Ratio calculator').click(); type('gearNow', '240'); type('gearGoal', '300')
    ok('final drive', q('#gearResult').textContent.includes('3.42 to 2.74'))
    q('#gearUse').click(); ok('ratio copied', JSON.parse(last('draft').values)[2] === '2.74')
    q('#gearField').value = '7'; q('#gearField').onchange(); type('gearNow', '150'); type('gearGoal', '200'); ok('overlap refused', q('#gearUse').disabled)
    type('gearGoal', '160'); ok('single gear', !q('#gearUse').disabled && q('#gearResult').textContent.includes('0.96'))

    // Starter tune
    q('#openStarter').click(); type('s_mass', '1520'); type('s_front', '54')
    ok('starter saved for this car', JSON.parse(last('build').inputs).mass === '1520' && last('build').summary.includes('Camber'))
    button('Use this tune').click(); await confirmDialog(); await until('starter in sheet', () => q('#v13').value === '-1.7' && q('#v2').value === '2.74')

    // Driver report
    q('#openReport').click(); q('#addReport').click(); ok('report', JSON.parse(last('reports').items)[0].text.includes('back slides'))
    button('Solved, remove').click(); ok('report removed', last('reports').items === '[]')

    // Test, finish, tick, apply
    q('#save').click(); await wait(); ok('saved', last('save').inc === '0.2')
    for (let i = 0; i < 400 && button('Finish test').disabled; i++) await wait(50)
    button('Finish test').click(); await until('suggestions', () => all('#test .fix').length >= 2 && q('#apply').disabled && !q('#tuneCount').hidden)
    const tick = q('#test input[type=checkbox]'); tick.click(); await wait(300)
    ok('tick stays', tick.isConnected && tick.checked && JSON.parse(last('check').ids).length === 1)
    q('#apply').click(); await wait(); if (q('#ask').open) { q('#ask .main').click(); } await until('applied', () => last('apply') && !q('#apply'))

    // Track
    press('3'); await until('map drawn', () => q('#mapEmpty').hidden)
    press('4'); await wait(); const r = button('Route', q('#files')); r.click(); await until('route file', () => button('Show on map')); button('Show on map').click()
    await until('saved route', () => !q('#track').hidden && !q('#liveRoute').hidden && q('#routeText').textContent.includes('km'))
    button('Next mark').click(); await until('mark details', () => q('#point p').textContent !== 'No problem marked here'); q('#zoomIn').click(); q('#fit').click()
    q('#eventTabs [data-v=run]').click(); ok('run rates', all('.rate').length === 7)
    q('#liveRoute').click(); await until('back to live', () => q('#liveRoute').hidden); q('#eventTabs [data-v=moments]').click()

    // Garage: copy an older setup into the sheet
    press('4'); await wait(); const old = button('Saved setup', q('#files')); ok('files', old); old.click()
    await until('file opens', () => q('#viewer textarea')?.value.includes('Front PSI=')); button('Copy into my sheet').click(); await wait(); if (q('#ask').open) { q('#ask .main').click(); }
    await until('setup copied', () => !q('#tune').hidden && q('#v20').value === '92.4')
    for (const b of all('#driveTabs button')) { press('1'); b.click(); await wait(60) }
    await until('tables', () => all('#engine tr').length > 30 && all('#surface tr').length === 14)
    ok(failed, !failed)
    document.title = 'MENU_PASS'
  } catch (e) { document.title = 'MENU_FAIL ' + e.message }
})()
