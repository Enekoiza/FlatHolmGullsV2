import { useState } from 'react';
import type { ChangeEvent } from 'react';
import { compressImage } from '../../utils';
import { CloseIcon, ImageIcon } from '../icons';
import { PhotoThumbnail } from './PhotoThumbnail';
import { ALLOWED_PHOTO_TYPES, MAX_PHOTO_BYTES, MAX_PHOTOS, nextDraftId } from './record-form';
import type { BirdDraft, BirdUpdate } from './record-form';
import { ERROR, LABEL } from './styles';

export function PhotoPicker({
  bird,
  onUpdate,
  onProcessingChange,
}: {
  bird: BirdDraft;
  onUpdate: BirdUpdate;
  onProcessingChange: (processing: boolean) => void;
}) {
  const [processing, setProcessing] = useState(false);
  const { photos } = bird;
  const full = photos.length >= MAX_PHOTOS;

  const onPick = async (e: ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(e.target.files ?? []);
    e.target.value = ''; // lets the same file(s) be picked again later
    if (selected.length === 0) return;

    const room = MAX_PHOTOS - photos.length;
    const accepted = selected.slice(0, room);
    // Collected rather than set immediately: the room-limit message would otherwise be
    // overwritten below by the post-compression rejection message (or vice versa), silently
    // dropping whichever one lost the race instead of telling the observer about both.
    const messages: string[] = [];
    if (selected.length > accepted.length) {
      messages.push(`You can attach up to ${MAX_PHOTOS} photos.`);
    }
    if (accepted.length === 0) {
      onUpdate(() => ({ photoError: messages.join(' ') }));
      return;
    }

    setProcessing(true);
    onProcessingChange(true);
    try {
      // Sequential rather than Promise.all: each compressImage call decodes a full-resolution
      // camera photo (12-48MP) via createImageBitmap + canvas — running up to MAX_PHOTOS of
      // those at once risks a memory/CPU spike on exactly the kind of device (a phone, in the
      // field) this form targets.
      const compressed: File[] = [];
      for (const f of accepted) {
        compressed.push(await compressImage(f));
      }

      const usable: File[] = [];
      const rejectedNames: string[] = [];
      for (const file of compressed) {
        if (file.size > MAX_PHOTO_BYTES || !ALLOWED_PHOTO_TYPES.includes(file.type)) {
          rejectedNames.push(file.name);
        } else {
          usable.push(file);
        }
      }

      if (rejectedNames.length > 0) {
        messages.push(
          `${rejectedNames.join(', ')} couldn't be attached — photos must be JPEG, PNG or WebP and 5MB or smaller.`,
        );
      }
      const added = usable.map((file) => ({ id: nextDraftId(), file }));
      onUpdate((current) => ({ photoError: messages.join(' '), photos: [...current.photos, ...added] }));
    } finally {
      setProcessing(false);
      onProcessingChange(false);
    }
  };

  const remove = (id: number) =>
    onUpdate((current) => ({ photoError: '', photos: current.photos.filter((p) => p.id !== id) }));

  return (
    <div>
      <span className={LABEL}>Photos</span>
      <label
        className={`flex items-center gap-[11px] rounded-[10px] border border-dashed border-[#cbbb99] bg-cream-3 px-3.5 py-3 text-[13.5px] text-[#6b7a7d] ${
          processing || full ? 'cursor-not-allowed opacity-60' : 'cursor-pointer'
        }`}
      >
        <ImageIcon />
        <span>
          {processing
            ? 'Processing…'
            : photos.length > 0
              ? `${photos.length} of ${MAX_PHOTOS} photo${photos.length === 1 ? '' : 's'} added`
              : `Add photos (optional, up to ${MAX_PHOTOS})`}
        </span>
        <input
          type="file"
          accept="image/*"
          multiple
          onChange={(e) => void onPick(e)}
          disabled={processing || full}
          className="hidden"
        />
      </label>
      {bird.photoError && <div className={ERROR}>{bird.photoError}</div>}
      {photos.length > 0 && (
        <div className="mt-2.5 flex flex-wrap gap-2.5">
          {photos.map((p) => (
            <div key={p.id} className="relative h-[68px] w-[68px] overflow-hidden rounded-[10px] border border-line-2">
              <PhotoThumbnail file={p.file} />
              <button
                type="button"
                onClick={() => remove(p.id)}
                aria-label="Remove photo"
                className="absolute right-1 top-1 flex h-5 w-5 cursor-pointer items-center justify-center rounded-full bg-black/60 text-white"
              >
                <CloseIcon width={12} height={12} />
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
