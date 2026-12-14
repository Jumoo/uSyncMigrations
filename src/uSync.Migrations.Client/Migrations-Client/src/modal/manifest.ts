const modal: UmbExtensionManifest = {
  type: "modal",
  alias: "usync-migration-complete-modal",
  name: "Migration Complete Modal",
  js: () => import("./completed-modal.element"),
};

const uploadModal: UmbExtensionManifest = {
  type: "modal",
  alias: "usync-migration-upload-modal",
  name: "Migration Upload Modal",
  js: () => import("./upload-modal.element"),
};

export const manifests = [modal, uploadModal];
