// Stands in for the app when Menu.html runs in a normal browser. Plays back menu-session.js, which the self test
// records from the real engine. Used by menu-check.js and for the online demo.
;(() => {
  const S = window.SESSION
  let page = () => {}, at = 0, timer, top = false, text = 'Simulated drive, 2025 Ford Mustang GTD', draft = ''
  const log = (window.SENT = []), copy = (o) => JSON.parse(JSON.stringify(o))
  const post = (m) => page({ data: copy(m) }), all = (list) => list.forEach(post)
  const say = (t, bad = false) => post({ t: 'say', text: t, bad })
  const last = (list, t) => list.filter((m) => m.t === t).at(-1)
  const status = () => post({ t: 'status', text, problem: '', top })
  let carNow = copy(last(S.drive, 'car')), runNow = copy(last(S.drive, 'run')), phase = 'drive', archive = false
  const tick = () => {
    for (;;) {
      const m = S.drive[at++]
      if (!m) { at = S.drive.findIndex((x) => x.t === 'live'); return }
      if (m.t === 'prefs' || m.t === 'status' || m.t === 'car') continue
      if (phase === 'drive') { if (m.t === 'run') runNow = m; if (m.t !== 'route' || !archive) post(m) } else if (m.t === 'live') post(m)
      if (m.t === 'live') return
    }
  }
  const play = () => { clearInterval(timer); timer = setInterval(tick, 83) }
  const restart = () => { phase = 'drive'; archive = false; at = 0; post(S.drive.find((m) => m.t === 'run')); post({ t: 'events', list: [] }); play() }
  const act = {
    ready() {
      post({ t: 'prefs', prefs: JSON.stringify(window.DEMO_PREFS || {}) }); status(); post({ ...carNow, draft })
      // Start part way in, so there is something to see.
      const start = window.DEMO_START ?? 300; let n = 0
      while (n < start) { const m = S.drive[at++]; if (m.t === 'live') n++; if (!['prefs', 'status', 'car'].includes(m.t) && (m.t !== 'live' || n > start - 130)) post(m) }
      if (!window.DEMO_STILL) play()
    },
    top() { top = !top; status() },
    reset() { restart(); say('Run saved. A new one has started.') },
    skip() { restart(); say('New test started with the same setup.') },
    draft(m) { draft = JSON.stringify(m) },
    discard() { draft = ''; post(carNow); post(runNow); say('The saved setup is back.') },
    save(m) { draft = ''; Object.assign(carNow, { values: JSON.parse(m.values), locks: JSON.parse(m.locks), increment: m.inc, drift: m.drift === 'true' }); post(carNow); restart(); say('Setup saved. Drive above 35 km/h to test it.') },
    reports(m) { carNow.reports = JSON.parse(m.items) },
    finish() { phase = 'done'; runNow = last(S.finish, 'run'); post(runNow) },
    apply(m) { draft = ''; const ids = JSON.parse(m.ids); for (const c of runNow.review.cards) if (ids.includes(c.field)) carNow.values[c.field] = c.to; post(carNow); restart(); say('Changes saved. Drive the same route to compare.') },
    build(m) { if (m.save === 'version') say('Starter tune saved to the garage.') },
    garage() { post(last(S.garage, 'garage')) }, files() { post(last(S.garage, 'files')) },
    read(m) { const f = S.garage.find((x) => x.t === 'file' && x.file === m.file); f ? post(f) : say('This file is not part of the demo.', true) },
    track() { archive = true; all(S.route.filter((m) => m.t === 'route')) },
    currentTrack() { archive = false; const pts = S.drive.slice(0, at).filter((m) => m.t === 'route'), l = pts.at(-1); if (l) post({ ...l, reset: true, pts: pts.flatMap((m) => m.pts) }) },
    write() { say('The demo does not keep notes.') }, load() { post({ t: 'page', page: 'tune' }) },
    openFile() { say('This opens in the desktop app.') }, openFolder() { say('This opens in the desktop app.') }, attach() { say('This opens in the desktop app.') },
  }
  window.chrome = window.chrome || {}
  window.chrome.webview = {
    addEventListener: (_, fn) => (page = fn),
    postMessage: (s) => { const m = JSON.parse(s); log.push(m); act[m.cmd]?.(m) },
  }
})()
