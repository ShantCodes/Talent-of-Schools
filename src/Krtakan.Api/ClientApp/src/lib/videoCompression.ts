type ProgressCallback = (percent: number) => void;

/** Re-encodes an MP4 locally with browser-native media APIs. */
export async function compressVideoInBrowser(file: File, onProgress: ProgressCallback): Promise<File> {
  if (typeof MediaRecorder === 'undefined' || !HTMLCanvasElement.prototype.captureStream) {
    throw new Error('This browser cannot compress videos. Please use an up-to-date Chrome, Edge, Firefox, or Safari browser.');
  }
  const sourceUrl = URL.createObjectURL(file);
  const video = document.createElement('video');
  video.preload = 'auto';
  video.playsInline = true;
  video.volume = 0;
  video.src = sourceUrl;
  let animationFrame = 0;
  let recorder: MediaRecorder | null = null;
  let outputStream: MediaStream | null = null;
  try {
    await new Promise<void>((resolve, reject) => {
      video.onloadedmetadata = () => resolve();
      video.onerror = () => reject(new Error('The selected MP4 could not be decoded by this browser.'));
    });
    if (!Number.isFinite(video.duration) || video.duration <= 0 || !video.videoWidth || !video.videoHeight) {
      throw new Error('The selected video has invalid dimensions or duration.');
    }
    const scale = Math.min(1, 1280 / video.videoWidth, 1280 / video.videoHeight);
    const width = Math.max(2, Math.floor((video.videoWidth * scale) / 2) * 2);
    const height = Math.max(2, Math.floor((video.videoHeight * scale) / 2) * 2);
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext('2d');
    if (!context) throw new Error('Your browser could not initialize video compression.');
    const canvasStream = canvas.captureStream(24);
    const captureVideo = video as HTMLVideoElement & { captureStream?: () => MediaStream; mozCaptureStream?: () => MediaStream };
    const sourceStream = captureVideo.captureStream?.() ?? captureVideo.mozCaptureStream?.();
    if (!sourceStream) throw new Error('This browser cannot capture the video audio track for compression.');
    outputStream = new MediaStream([...canvasStream.getVideoTracks(), ...sourceStream.getAudioTracks()]);
    const mimeTypes = ['video/mp4;codecs=avc1.42E01E,mp4a.40.2', 'video/mp4', 'video/webm;codecs=vp9,opus', 'video/webm;codecs=vp8,opus', 'video/webm'];
    const mimeType = mimeTypes.find(type => MediaRecorder.isTypeSupported(type));
    if (!mimeType) throw new Error('This browser does not support a compatible MP4 or WebM video encoder.');
    const chunks: BlobPart[] = [];
    const result = await new Promise<Blob>((resolve, reject) => {
      try {
        recorder = new MediaRecorder(outputStream!, { mimeType, videoBitsPerSecond: 2_500_000, audioBitsPerSecond: 128_000 });
      } catch {
        reject(new Error('Your browser could not start its built-in video encoder.'));
        return;
      }
      recorder.ondataavailable = event => { if (event.data.size > 0) chunks.push(event.data); };
      recorder.onerror = () => reject(new Error('Video compression failed. Please try another browser or a smaller video.'));
      recorder.onstop = () => resolve(new Blob(chunks, { type: recorder?.mimeType || mimeType }));
      const drawFrame = () => {
        if (video.readyState >= HTMLMediaElement.HAVE_CURRENT_DATA) context.drawImage(video, 0, 0, width, height);
        onProgress(Math.min(99, Math.floor((video.currentTime / video.duration) * 100)));
        if (!video.paused && !video.ended) animationFrame = requestAnimationFrame(drawFrame);
      };
      video.onended = () => { if (recorder?.state === 'recording') recorder.stop(); };
      video.play().then(() => { drawFrame(); recorder?.start(1000); })
        .catch(() => reject(new Error('The browser could not play the selected video for compression.')));
    });
    if (!result.size) throw new Error('Video compression produced an empty file.');
    onProgress(100);
    // Avoid replacing a small/low-bitrate source with a larger re-encoded file.
    if (result.size >= file.size) return file;
    const extension = result.type.includes('mp4') ? '.mp4' : '.webm';
    return new File([result], file.name.replace(/\.mp4$/i, '') + '-compressed' + extension, { type: result.type });
  } finally {
    cancelAnimationFrame(animationFrame);
    outputStream?.getTracks().forEach(track => track.stop());
    video.pause();
    video.removeAttribute('src');
    video.load();
    URL.revokeObjectURL(sourceUrl);
  }
}
