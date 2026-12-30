// Decode each clip once. Both the scope and the speakers use this same buffer.
// Only a click starts the live audio context. The first trace can load before Blazor.
const clips = new Map()
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)')
let msPerDivision = 1
let decoder, levels, audio, source, started, frame
let panel, dry, wet, view, track
let sound = 'overdrive', scale = 'fit', loop = false, position = 0
let request = 0, pending = false

async function get(url) {
    const response = await fetch(url)
    if (!response.ok) throw new Error(url)
    return response
}

function clip(name) {
    if (!clips.has(name)) {
        decoder ??= new OfflineAudioContext(1, 1, 44100)
        levels ??= get('demo/levels.json').then(r => r.json()).catch(error => {
            levels = null
            throw error
        })
        const decoded = get('demo/' + name + '.mp3').then(r => r.arrayBuffer()).then(bytes => decoder.decodeAudioData(bytes))
        clips.set(name, Promise.all([decoded, levels]).then(([buffer, gains]) => {
            // Playing the buffer can detach a channel view. Keep the scope data independent.
            const samples = buffer.getChannelData(0).slice()
            let peak = 0, energy = 0
            for (const sample of samples) {
                peak = Math.max(peak, Math.abs(sample))
                energy += sample * sample
            }
            if (!(peak > 0 && gains[name] > 0)) throw new Error(name)
            return { buffer, samples, peak, gain: gains[name], rms: Math.sqrt(energy / samples.length) / gains[name] }
        }).catch(error => {
            clips.delete(name)
            throw error
        }))
    }
    return clips.get(name)
}

function surface(canvas) {
    const w = canvas.clientWidth, h = canvas.clientHeight
    const ratio = devicePixelRatio || 1
    canvas.width = Math.round(w * ratio)
    canvas.height = Math.round(h * ratio)
    const ctx = canvas.getContext('2d')
    ctx.scale(ratio, ratio)
    return { ctx, w, h }
}

// Fit uses one peak per clip, never one per frame. True level removes the playback
// gains, then fits the larger of the two original peaks to the same vertical range.
function factor(clip) {
    if (scale === 'fit') return 1 / clip.peak
    return 1 / (clip.gain * Math.max(dry.peak / dry.gain, wet.peak / wet.gain))
}

function trace(time) {
    const { ctx, w, h } = view
    ctx.clearRect(0, 0, w, h)
    const count = Math.round(10 * msPerDivision * wet.buffer.sampleRate / 1000)
    const first = Math.max(0, Math.min(Math.round(time * wet.buffer.sampleRate), wet.samples.length - count))
    function line(clip, reference) {
        const amplitude = h * 0.46 * factor(clip)
        ctx.beginPath()
        ctx.setLineDash(reference ? [5, 4] : [])
        ctx.strokeStyle = reference ? view.dim : view.ink
        ctx.lineWidth = reference ? 1.5 : 2
        ctx.lineJoin = 'round'
        for (let i = 0; i < count; i++) {
            const sample = clip.samples[first + i] ?? 0
            ctx.lineTo(i * w / (count - 1), h / 2 - sample * amplitude)
        }
        ctx.stroke()
    }
    if (wet !== dry) line(dry, true)
    line(wet, false)
}

// Preserve both peaks in each pixel of the full recording. The range thumb is the playhead.
function overview() {
    const { ctx, w, h } = track
    ctx.clearRect(0, 0, w, h)
    const stride = wet.samples.length / w
    ctx.fillStyle = view.ink
    for (let x = 0; x < w; x++) {
        let high = 0, low = 0
        for (let i = Math.floor(x * stride); i < Math.floor((x + 1) * stride); i++) {
            const sample = wet.samples[i]
            high = Math.max(high, sample)
            low = Math.min(low, sample)
        }
        const size = h * 0.49 / wet.peak
        ctx.fillRect(x, h / 2 - high * size, 1, Math.max(1, (high - low) * size))
    }
}

function resize() {
    if (!panel) return
    view = surface(panel.querySelector('.wave'))
    track = surface(panel.querySelector('.scope-track canvas'))
    const style = getComputedStyle(panel)
    view.ink = style.getPropertyValue('--ink').trim()
    view.dim = style.getPropertyValue('--dim').trim()
    if (wet) {
        overview()
        trace(position)
    }
}

function cursor() {
    const slider = panel.querySelector('input[type=range]')
    slider.value = Math.round(position * 1000)
    slider.setAttribute('aria-valuetext', position.toFixed(2) + ' seconds')
    panel.querySelector('[data-time]').firstChild.nodeValue = position.toFixed(2) + ' / ' + (wet?.buffer.duration ?? 3).toFixed(2) + ' s'
}

function sync(message = '') {
    const selected = panel.querySelector('[data-sound="' + sound + '"]')
    for (const button of panel.querySelectorAll('[data-sound]')) {
        button.classList.toggle('on', button === selected)
        button.setAttribute('aria-pressed', String(button === selected && !!source))
    }
    for (const button of panel.querySelectorAll('[data-scale]')) {
        button.setAttribute('aria-pressed', String(button.dataset.scale === scale))
    }
    for (const about of panel.querySelectorAll('[data-about]')) about.hidden = about.dataset.about !== sound
    panel.querySelector('[data-loop]').checked = loop
    panel.querySelector('select').value = String(msPerDivision)
    panel.querySelector('[data-wet]').hidden = sound === 'dry'
    panel.querySelector('.scope-key').classList.toggle('solo', sound === 'dry')
    panel.querySelector('.scope-message').textContent = message
    const slider = panel.querySelector('input[type=range]')
    slider.disabled = !wet
    slider.max = Math.round((wet?.buffer.duration ?? 3) * 1000)
    const delta = wet ? 20 * Math.log10(wet.rms / dry.rms) : 0
    const level = (delta > 0 ? '+' : '') + delta.toFixed(1) + ' dB RMS'
    panel.querySelector('[data-level]').textContent = wet && dry !== wet ? level : ''
    const zoom = scale === 'fit' ? 'Peaks fitted separately.' : 'Both traces use the same scale.'
    const description = sound === 'dry' ? 'Dry guitar.' : 'Dashed dry input and solid ' + selected.textContent + ' through a cabinet. ' + zoom + ' Level change ' + level + '.'
    panel.querySelector('.wave').setAttribute('aria-label', description)
    cursor()
    resize()
}

function tick() {
    position = (audio.currentTime - started) % wet.buffer.duration
    cursor()
    if (!reducedMotion.matches) trace(position)
    frame = requestAnimationFrame(tick)
}

function stop() {
    cancelAnimationFrame(frame)
    if (!source) return
    source.onended = null
    source.stop()
    source.disconnect()
    source = null
}

function play() {
    const seeking = !!source
    stop()
    if (position >= wet.buffer.duration) position = 0
    source = audio.createBufferSource()
    source.buffer = wet.buffer
    source.loop = loop
    source.connect(audio.destination)
    source.onended = () => {
        stop()
        position = 0
        sync()
    }
    started = audio.currentTime - position
    source.start(0, position)
    if (seeking) {
        cursor()
        trace(position)
    } else sync()
    frame = requestAnimationFrame(tick)
}

async function choose(name, listen) {
    const id = ++request
    const changed = name !== sound
    stop()
    if (changed) {
        sound = name
        wet = null
        position = 0
    }
    pending = listen
    sync(wet ? '' : 'Loading…')
    try {
        if (listen) audio ??= new AudioContext()
        const [input, output] = await Promise.all([clip('dry'), clip(name), listen && audio.resume()])
        if (id !== request) return
        dry = input
        wet = output
        pending = false
        if (listen) play()
        else sync()
    } catch {
        if (id !== request) return
        stop()
        pending = false
        sync('Cannot play this clip. Press a sound to retry.')
    }
}

document.addEventListener('click', event => {
    const button = event.target.closest?.('.hear button')
    if (!button || !panel) return
    if (button.dataset.scale) {
        scale = button.dataset.scale
        sync(panel.querySelector('.scope-message').textContent)
    } else if (button.dataset.sound === sound && (source || pending)) {
        ++request
        pending = false
        stop()
        if (wet) sync()
        else choose(sound, false)
    } else if (button.dataset.sound) {
        choose(button.dataset.sound, true)
    }
})

document.addEventListener('input', event => {
    if (!panel || !panel.contains(event.target)) return
    if (event.target.matches('[data-loop]')) {
        loop = event.target.checked
        if (source) source.loop = loop
    } else if (event.target.matches('select')) {
        msPerDivision = Number(event.target.value)
        if (wet) trace(position)
    } else if (wet && event.target.matches('input[type=range]')) {
        position = event.target.valueAsNumber / 1000
        if (source) play()
        else {
            cursor()
            trace(position)
        }
    }
})

// Blazor replaces the static home once. Keep the same source and seek position
// across that replacement, but cancel playback and outstanding requests on navigation.
const size = new ResizeObserver(resize)
function mount() {
    const next = document.querySelector('main.app .hear, html:not(.opening) .hear')
    if (next === panel) return
    size.disconnect()
    panel = next
    if (!panel) {
        ++request
        pending = false
        stop()
        position = 0
        return
    }
    size.observe(panel.querySelector('.wave'))
    if (wet || pending) sync(wet ? '' : 'Loading…')
    else choose(sound, false)
}
matchMedia('(prefers-color-scheme: dark)').addEventListener('change', resize)
new MutationObserver(mount).observe(document.getElementById('app'), { childList: true, subtree: true })
mount()
