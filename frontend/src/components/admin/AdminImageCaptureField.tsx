import { useCallback, useEffect, useRef, useState } from 'react';
import {
  Box,
  Button,
  Stack,
  Typography,
  Alert,
  CircularProgress,
} from '@mui/material';
import { useTranslation } from 'react-i18next';
import { adminApi } from '../../services/api';
import { resolveImageSrc } from '../../utils/imageUrl';

type Props = {
  imageUrl: string;
  onImageUrlChange: (url: string) => void;
  /** When false, camera is stopped (e.g. parent dialog closed). */
  active: boolean;
};

export default function AdminImageCaptureField({ imageUrl, onImageUrlChange, active }: Props) {
  const { t } = useTranslation();
  const videoRef = useRef<HTMLVideoElement>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const [cameraError, setCameraError] = useState<string | null>(null);
  const [scanning, setScanning] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);

  const stopCamera = useCallback(() => {
    streamRef.current?.getTracks().forEach((track) => track.stop());
    streamRef.current = null;
    if (videoRef.current) {
      videoRef.current.srcObject = null;
    }
    setScanning(false);
  }, []);

  const startCamera = useCallback(async () => {
    setCameraError(null);
    stopCamera();
    if (!videoRef.current) return;

    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: 'environment' },
        audio: false,
      });
      streamRef.current = stream;
      videoRef.current.srcObject = stream;
      await videoRef.current.play();
      setScanning(true);
    } catch (e) {
      setCameraError(e instanceof Error ? e.message : String(e));
      setScanning(false);
    }
  }, [stopCamera]);

  useEffect(() => {
    if (active) {
      const timer = window.setTimeout(() => startCamera(), 150);
      return () => {
        window.clearTimeout(timer);
        stopCamera();
      };
    }
    stopCamera();
    setCameraError(null);
    setUploadError(null);
    return undefined;
  }, [active, startCamera, stopCamera]);

  const uploadFile = async (file: File) => {
    setUploadError(null);
    setUploading(true);
    try {
      const { url } = await adminApi.uploadImage(file);
      onImageUrlChange(url);
    } catch {
      setUploadError(t('admin.imageUploadFailed'));
    } finally {
      setUploading(false);
    }
  };

  const captureFromCamera = async () => {
    const video = videoRef.current;
    if (!video || !video.videoWidth) return;

    setUploadError(null);
    const canvas = document.createElement('canvas');
    canvas.width = video.videoWidth;
    canvas.height = video.videoHeight;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    ctx.drawImage(video, 0, 0);

    const blob = await new Promise<Blob | null>((resolve) =>
      canvas.toBlob(resolve, 'image/jpeg', 0.92)
    );
    if (!blob) {
      setUploadError(t('admin.imageUploadFailed'));
      return;
    }
    await uploadFile(new File([blob], 'category-photo.jpg', { type: 'image/jpeg' }));
  };

  const onPickFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;
    await uploadFile(file);
  };

  const previewSrc = resolveImageSrc(imageUrl);

  return (
    <Stack spacing={2}>
      <Typography variant="subtitle2" color="text.secondary">
        {t('admin.categoryImageHint')}
      </Typography>

      {cameraError && <Alert severity="warning">{cameraError}</Alert>}
      {uploadError && <Alert severity="error">{uploadError}</Alert>}

      <Box
        sx={{
          position: 'relative',
          width: '100%',
          bgcolor: 'grey.900',
          borderRadius: 2,
          overflow: 'hidden',
          minHeight: 180,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
        }}
      >
        <video
          ref={videoRef}
          muted
          playsInline
          style={{ width: '100%', maxHeight: 280, objectFit: 'contain' }}
        />
        {!scanning && !cameraError && (
          <Typography
            variant="body2"
            sx={{ position: 'absolute', color: 'common.white', opacity: 0.75 }}
          >
            {t('admin.scanning')}
          </Typography>
        )}
        {uploading && (
          <CircularProgress
            size={40}
            sx={{ position: 'absolute', color: 'common.white' }}
          />
        )}
      </Box>

      <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap', gap: 1 }}>
        <Button
          variant="contained"
          onClick={captureFromCamera}
          disabled={!scanning || uploading}
        >
          {t('admin.capturePhoto')}
        </Button>
        <Button component="label" variant="outlined" disabled={uploading}>
          {t('admin.uploadBarcodeImage')}
          <input type="file" accept="image/*" capture="environment" hidden onChange={onPickFile} />
        </Button>
        {!scanning && !cameraError && (
          <Button variant="text" onClick={startCamera} disabled={uploading}>
            {t('admin.startCamera')}
          </Button>
        )}
      </Stack>

      {previewSrc && (
        <Box sx={{ display: 'flex', justifyContent: 'center' }}>
          <Box
            sx={{
              width: 120,
              height: 120,
              borderRadius: 2,
              overflow: 'hidden',
              border: (theme) => `1px solid ${theme.palette.divider}`,
              bgcolor: 'background.paper',
            }}
          >
            <img
              src={previewSrc}
              alt="preview"
              style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
            />
          </Box>
        </Box>
      )}
    </Stack>
  );
}