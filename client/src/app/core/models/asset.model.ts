// Numeric values match the ElectronicLibrary.Domain.Enums ordinals — no JsonStringEnumConverter is
// configured server-side, so these come across the wire as plain numbers.
export enum AssetType {
  Score = 0,
  Diploma = 1,
  Poster = 2,
  Recording = 3
}

export enum AssetStatus {
  Pending = 0,
  Ready = 1
}

export enum AssetSource {
  Blob = 0,
  GoogleDrive = 1
}

// labelKey points at a translation key (assets.types.<ordinal> in the i18n JSON files) — resolve it
// through the `translate` pipe/service, don't render it directly.
// Score is not uploadable: Google Drive is the source of truth for scores, and they arrive through the Drive sync.
// Recording is deferred — the Function doesn't process that prefix yet.
export const UPLOADABLE_ASSET_TYPES: { value: AssetType; labelKey: string }[] = [
  { value: AssetType.Diploma, labelKey: 'assets.types.1' },
  { value: AssetType.Poster, labelKey: 'assets.types.2' }
];

export const ALL_ASSET_TYPES: { value: AssetType; labelKey: string }[] = [
  { value: AssetType.Score, labelKey: 'assets.types.0' },
  ...UPLOADABLE_ASSET_TYPES,
  { value: AssetType.Recording, labelKey: 'assets.types.3' }
];

export function assetTypeLabelKey(type: AssetType): string {
  return `assets.types.${type}`;
}

export function assetStatusLabelKey(status: AssetStatus): string {
  return status === AssetStatus.Ready ? 'assets.status.ready' : 'assets.status.pending';
}

export interface AssetModel {
  id: string;
  type: AssetType;
  status: AssetStatus;
  source: AssetSource;
  // Null for Google Drive assets: the file stays on Drive and externalUrl links to it.
  blobName: string | null;
  title: string;
  contentType: string;
  sizeBytes: number;
  uploadedBy: string;
  thumbnailUrl: string | null;
  externalUrl: string | null;
  // Google Drive only: the folder path below the synced root, e.g. "A" or "A/Chopin".
  folder: string | null;
}

export function assetDisplayName(asset: AssetModel): string {
  return asset.title || asset.blobName || '';
}

// The first segment of a Google Drive asset's folder: the letter the library is organised by.
export function assetTopFolder(asset: AssetModel): string | null {
  return asset.folder ? asset.folder.split('/')[0] : null;
}

export interface CreateAssetUploadSasRequest {
  fileName: string;
  contentType: string;
  type: AssetType;
}

export interface AssetUploadSasModel {
  uploadUrl: string;
  blobName: string;
}
