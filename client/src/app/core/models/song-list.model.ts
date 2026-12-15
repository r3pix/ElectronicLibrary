import { AssetModel } from './asset.model';

export interface SongListModel {
  id: string;
  name: string;
  // Public lists are visible to everyone who can browse the library and editable by every account; private ones are
  // only for their owner.
  isPublic: boolean;
  // Empty when the owner's account has no name.
  ownerName: string;
  itemCount: number;
  isMine: boolean;
  // Songs, their order and the name: any account on a public list, never a guest.
  canEdit: boolean;
  // Deleting the list and changing its visibility: the owner, or an admin on a public list.
  canManage: boolean;
  // Only meaningful when the lists were requested for an asset.
  containsAsset: boolean;
}

export interface SongListDetailsModel {
  list: SongListModel;
  assets: AssetModel[];
}

export interface SongListRequest {
  name: string;
  isPublic: boolean;
}

// Same limit as SongListRules.NameMaxLength on the API.
export const SONG_LIST_NAME_MAX_LENGTH = 200;
