// talks to the local usync-migrate server (which talks to the site).

export type EditorStatus =
  | "Safe"
  | "Converted"
  | "Updated"
  | "NeedsV13Edition"
  | "Unknown"
  | "Unchecked";

export interface EditorInventoryItem {
  editorAlias: string;
  targetEditorAlias?: string;
  status: EditorStatus;
  migrator?: string;
  dataTypes: string[];
  propertyCount: number;
}

export interface Inventory {
  folderPath: string;
  items: { itemType: string; count: number }[];
  editors: EditorInventoryItem[];
}

export interface Session {
  connected: boolean;
  site?: string;
  clientId?: string;
  insecure: boolean;
  fromEnvironment: boolean;
  file?: string;
}

export interface LocalAnalysis {
  name: string;
  root: string;
  version?: number;
  unreadable: string[];
  inventory: Inventory;
}

export interface UpgradeMessage {
  status: "Info" | "Success" | "Warning" | "Error";
  upgrader: string;
  fileName: string;
  message?: string;
}

export interface SiteCheck {
  hasLegacyFolder: boolean;
  legacyFolderPath?: string;
  lastestFolder: string;
  latestVersion: string;
  ignoredFolders: string[];
  hasVersionSevenFolder: boolean;
  hasDefaultFolderConfig: boolean;
}

export interface UploadResult {
  success: boolean;
  message?: string;
  folderPath?: string;
  fileCount: number;
}

export interface ImportStatus {
  state: "Idle" | "Running" | "Complete" | "Failed";
  stage?: string;
  changes: number;
  errors: number;
  message?: string;
  errorItems?: { name: string; itemType?: string; message?: string }[];
}

const TOKEN_KEY = "usync-migrate-token";

/**
 *  the server puts a token in the URL fragment when it opens the browser.
 *  keep it for this tab, and take it out of the address bar.
 */
function getToken(): string {
  const match = /token=([^&]+)/.exec(window.location.hash);
  if (match) {
    sessionStorage.setItem(TOKEN_KEY, match[1]);
    history.replaceState(null, "", window.location.pathname);
  }
  return sessionStorage.getItem(TOKEN_KEY) ?? "";
}

async function request<T>(
  method: string,
  path: string,
  body?: unknown,
): Promise<T> {
  // read each time: the tool may have opened this tab with a new token in the fragment.
  const headers: Record<string, string> = {
    "X-Usync-Migrate-Token": getToken(),
  };
  let content: BodyInit | undefined;

  if (body instanceof FormData) {
    content = body;
  } else if (body !== undefined) {
    headers["Content-Type"] = "application/json";
    content = JSON.stringify(body);
  }

  const response = await fetch(`api/${path}`, {
    method,
    headers,
    body: content,
  });

  if (response.status === 401) {
    throw new Error(
      "This page isn't signed in to usync-migrate. Open it from the address the tool printed.",
    );
  }

  if (response.status === 204) return undefined as T;

  const data = await response.json().catch(() => undefined);
  if (!response.ok) {
    throw new Error(data?.message ?? `Request failed (${response.status})`);
  }
  return data as T;
}

export const api = {
  session: () => request<Session>("GET", "session"),
  connect: (site: string, clientId: string, clientSecret: string, insecure: boolean) =>
    request<Session>("POST", "connect", { site, clientId, clientSecret, insecure }),
  disconnect: () => request<Session>("POST", "disconnect"),

  file: () => request<LocalAnalysis | undefined>("GET", "files"),
  uploadFile: (file: File) => {
    const form = new FormData();
    form.append("file", file);
    return request<LocalAnalysis>("POST", "files", form);
  },

  push: (version: number, replace: boolean) =>
    request<UploadResult>("POST", "push", { version, replace }),

  check: () => request<SiteCheck>("GET", "site/check"),
  analyse: () =>
    request<{ inventory: Inventory; messages: UpgradeMessage[] }>("POST", "site/analyse"),
  upgrade: () => request<UpgradeMessage[]>("POST", "site/upgrade"),
  import: () => request<{ started: boolean }>("POST", "site/import"),
  importStatus: () => request<ImportStatus>("GET", "site/import-status"),
};
