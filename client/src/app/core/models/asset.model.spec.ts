import { AssetModel, AssetSource, AssetStatus, AssetType, assetDisplayName, assetTopFolder } from './asset.model';

function asset(overrides: Partial<AssetModel>): AssetModel {
  return {
    id: '1',
    type: AssetType.Score,
    status: AssetStatus.Ready,
    source: AssetSource.GoogleDrive,
    blobName: null,
    title: '',
    contentType: 'application/pdf',
    sizeBytes: 0,
    uploadedBy: 'Google Drive',
    thumbnailUrl: null,
    externalUrl: 'https://drive.google.com/file/d/1/view',
    folder: null,
    ...overrides
  };
}

describe('asset model helpers', () => {
  it('assetTopFolder returns the first folder segment', () => {
    expect(assetTopFolder(asset({ folder: 'N/Chopin' }))).toBe('N');
    expect(assetTopFolder(asset({ folder: 'A' }))).toBe('A');
  });

  it('assetTopFolder returns null for assets outside Drive folders', () => {
    expect(assetTopFolder(asset({ folder: null }))).toBeNull();
  });

  it('assetDisplayName falls back to the blob name, then to an empty string', () => {
    expect(assetDisplayName(asset({ title: 'Nocturne.pdf' }))).toBe('Nocturne.pdf');
    expect(assetDisplayName(asset({ source: AssetSource.Blob, blobName: 'scores/x.pdf' }))).toBe('scores/x.pdf');
    expect(assetDisplayName(asset({}))).toBe('');
  });
});
