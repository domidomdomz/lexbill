export const MAX_RECEIPT_BYTES = 5 * 1024 * 1024; // 5 MB

export const ALLOWED_RECEIPT_MIME_TYPES = new Set([
  'image/jpeg',
  'image/png',
  'image/webp',
  'application/pdf',
]);

export interface CompressReceiptOptions {
  maxDimension?: number;
  quality?: number;
  targetMimeType?: 'image/jpeg' | 'image/webp';
}

export interface CompressedReceiptResult {
  file: File;
  originalSize: number;
  compressedSize: number;
  wasCompressed: boolean;
  isImage: boolean;
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function computeScaledDimensions(
  width: number,
  height: number,
  maxDimension: number,
): { width: number; height: number } {
  if (width <= 0 || height <= 0 || maxDimension <= 0) {
    return { width: Math.max(1, width), height: Math.max(1, height) };
  }
  const largest = Math.max(width, height);
  if (largest <= maxDimension) {
    return { width, height };
  }
  const scale = maxDimension / largest;
  return {
    width: Math.max(1, Math.round(width * scale)),
    height: Math.max(1, Math.round(height * scale)),
  };
}

export async function compressReceiptFile(
  file: File,
  options: CompressReceiptOptions = {},
): Promise<CompressedReceiptResult> {
  const mime = file.type.toLowerCase();
  const isPdf = mime === 'application/pdf' || file.name.toLowerCase().endsWith('.pdf');
  const isImage = mime.startsWith('image/');

  if (!isPdf && !isImage) {
    throw new Error('Unsupported file type. Upload a JPEG, PNG, WebP image, or PDF.');
  }

  if (isPdf) {
    if (file.size > MAX_RECEIPT_BYTES) {
      throw new Error('PDF exceeds the 5 MB upload limit.');
    }
    return {
      file,
      originalSize: file.size,
      compressedSize: file.size,
      wasCompressed: false,
      isImage: false,
    };
  }

  const maxDimension = options.maxDimension ?? 1600;
  const quality = options.quality ?? 0.8;
  const targetMime = options.targetMimeType ?? 'image/jpeg';

  const compressedBlob = await encodeImageToBlob(file, maxDimension, quality, targetMime);

  if (compressedBlob && (compressedBlob.size < file.size || file.size > MAX_RECEIPT_BYTES)) {
    const ext = targetMime === 'image/webp' ? '.webp' : '.jpg';
    const baseName = file.name.replace(/\.[^.]+$/, '') || 'receipt';
    const compressedFile = new File([compressedBlob], `${baseName}${ext}`, {
      type: targetMime,
      lastModified: Date.now(),
    });

    if (compressedFile.size > MAX_RECEIPT_BYTES) {
      throw new Error('Compressed receipt still exceeds the 5 MB upload limit.');
    }

    return {
      file: compressedFile,
      originalSize: file.size,
      compressedSize: compressedFile.size,
      wasCompressed: true,
      isImage: true,
    };
  }

  if (file.size > MAX_RECEIPT_BYTES) {
    throw new Error('Receipt image exceeds the 5 MB upload limit.');
  }

  return {
    file,
    originalSize: file.size,
    compressedSize: file.size,
    wasCompressed: false,
    isImage: true,
  };
}

async function encodeImageToBlob(
  file: File,
  maxDimension: number,
  quality: number,
  targetMime: 'image/jpeg' | 'image/webp',
): Promise<Blob | null> {
  if (typeof document === 'undefined' || typeof URL === 'undefined') {
    return null;
  }

  const objectUrl = URL.createObjectURL(file);
  try {
    const img = await loadImage(objectUrl);
    const { width, height } = computeScaledDimensions(
      img.naturalWidth || img.width,
      img.naturalHeight || img.height,
      maxDimension,
    );

    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext('2d');
    if (!ctx) {
      return null;
    }

    // Fill white background so transparent PNGs compress cleanly to JPEG.
    if (targetMime === 'image/jpeg') {
      ctx.fillStyle = '#FFFFFF';
      ctx.fillRect(0, 0, width, height);
    }
    ctx.drawImage(img, 0, 0, width, height);

    return await new Promise<Blob | null>((resolve) => {
      canvas.toBlob((blob) => resolve(blob), targetMime, quality);
    });
  } catch {
    return null;
  } finally {
    URL.revokeObjectURL(objectUrl);
  }
}

function loadImage(src: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const img = new Image();
    img.onload = () => resolve(img);
    img.onerror = (err) => reject(err);
    img.src = src;
  });
}
