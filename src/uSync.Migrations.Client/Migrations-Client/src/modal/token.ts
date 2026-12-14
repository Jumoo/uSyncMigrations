import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { SyncLegacyUploadResult } from "../api";

export type CompleteModalData = {};
export type CompleteModalResult = {};

export const USYNC_MIGRATION_COMPLETE_MODAL_TOKEN = new UmbModalToken<
  CompleteModalData,
  CompleteModalResult
>("usync-migration-complete-modal", {
  modal: {
    type: "dialog",
  },
});

export type UploadModalData = {
  /** the legacy folder on the site now (e.g. ~/uSync/v8) */
  legacyFolderPath?: string | null;
};
export type UploadModalResult = {
  result?: SyncLegacyUploadResult;
};

export const USYNC_MIGRATION_UPLOAD_MODAL_TOKEN = new UmbModalToken<
  UploadModalData,
  UploadModalResult
>("usync-migration-upload-modal", {
  modal: {
    type: "sidebar",
    size: "small",
  },
});
