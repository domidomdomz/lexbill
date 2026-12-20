import { describe, expect, it } from 'vitest';
import {
  compressReceiptFile,
  computeScaledDimensions,
  formatFileSize,
  MAX_RECEIPT_BYTES,
} from './receipt-compressor';

describe('receipt-compressor', () => {
  it('scales dimensions proportionally when exceeding maxDimension', () => {
    expect(computeScaledDimensions(3200, 1600, 1600)).toEqual({ width: 1600, height: 800 });
    expect(computeScaledDimensions(1200, 2400, 1600)).toEqual({ width: 800, height: 1600 });
    expect(computeScaledDimensions(800, 600, 1600)).toEqual({ width: 800, height: 600 });
  });

  it('formats byte sizes cleanly', () => {
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(2048)).toBe('2.0 KB');
    expect(formatFileSize(2 * 1024 * 1024)).toBe('2.00 MB');
  });

  it('passes valid PDFs through without compression', async () => {
    const pdfFile = new File([new Uint8Array([0x25, 0x50, 0x44, 0x46])], 'filing-receipt.pdf', {
      type: 'application/pdf',
    });
    const result = await compressReceiptFile(pdfFile);
    expect(result.wasCompressed).toBe(false);
    expect(result.isImage).toBe(false);
    expect(result.file).toBe(pdfFile);
  });

  it('rejects PDFs larger than 5 MB', async () => {
    const oversized = new File([new Uint8Array(MAX_RECEIPT_BYTES + 1)], 'huge.pdf', {
      type: 'application/pdf',
    });
    await expect(compressReceiptFile(oversized)).rejects.toThrow(/5 MB/);
  });

  it('rejects unsupported file types', async () => {
    const txt = new File(['hello'], 'notes.txt', { type: 'text/plain' });
    await expect(compressReceiptFile(txt)).rejects.toThrow(/Unsupported file type/);
  });
});
