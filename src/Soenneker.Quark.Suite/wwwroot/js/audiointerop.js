export function read(audio) {
    return {
        playing: !audio.paused && !audio.ended,
        duration: Number.isFinite(audio.duration) ? audio.duration : 0,
        position: audio.currentTime,
        volume: audio.muted ? 0 : audio.volume
    };
}

export async function toggle(audio) {
    if (!audio.paused) {
        audio.pause();
        return;
    }
    try {
        await audio.play();
    } catch (error) {
        if (error.name !== "AbortError") throw error;
    }
}

export function seek(audio, seconds) {
    audio.currentTime = seconds;
}

export function setVolume(audio, volume) {
    audio.volume = volume;
    audio.muted = false;
}
