import { LitElement, css, html, nothing } from "lit";
import { customElement, state } from "lit/decorators.js";
import {
  api,
  type ImportStatus,
  type Inventory,
  type LocalAnalysis,
  type Session,
  type SiteCheck,
  type UpgradeMessage,
  type UploadResult,
} from "./api";
import "./inventory.element";
import "./messages.element";

type Busy =
  | "file"
  | "connect"
  | "push"
  | "analyse"
  | "upgrade"
  | "import"
  | undefined;

/**
 *  the step-by-step migration screen.
 *
 *  1. pick the old site's uSync zip (analysed locally)
 *  2. connect to the new site (API user)
 *  3. send the files to the new site
 *  4. analyse them against the site
 *  5. upgrade
 *  6. import
 */
@customElement("usync-migrate-app")
export class AppElement extends LitElement {
  @state() private _session?: Session;
  @state() private _local?: LocalAnalysis;
  @state() private _check?: SiteCheck;
  @state() private _push?: UploadResult;
  @state() private _siteInventory?: Inventory;
  @state() private _siteMessages: UpgradeMessage[] = [];
  @state() private _upgradeMessages?: UpgradeMessage[];
  @state() private _import?: ImportStatus;

  @state() private _version = 9;
  @state() private _replace = false;
  @state() private _busy: Busy;
  @state() private _error?: string;

  // connect form
  @state() private _site = "";
  @state() private _clientId = "";
  @state() private _clientSecret = "";
  @state() private _insecure = false;

  #importTimer?: number;

  async connectedCallback() {
    super.connectedCallback();
    await this.#run(undefined, async () => {
      this._session = await api.session();
      this._site = this._session.site ?? "";
      this._clientId = this._session.clientId ?? "";

      const local = await api.file();
      if (local) this.#setLocal(local);
      if (this._session.connected) await this.#refreshSite();
    });
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    window.clearInterval(this.#importTimer);
  }

  /**
   *  run something, show it's busy, and show any error.
   */
  async #run(busy: Busy, action: () => Promise<void>) {
    this._busy = busy;
    this._error = undefined;
    try {
      await action();
    } catch (e) {
      this._error = e instanceof Error ? e.message : String(e);
    } finally {
      this._busy = undefined;
    }
  }

  #setLocal(local: LocalAnalysis) {
    this._local = local;
    if (local.version && local.version >= 8) {
      this._version = local.version >= 9 ? 9 : 8;
    }
  }

  async #refreshSite() {
    this._check = await api.check();
    this._import = await api.importStatus();
  }

  async #onFile(e: Event) {
    const file = (e.target as HTMLInputElement).files?.[0];
    if (!file) return;
    await this.#run("file", async () => {
      this.#setLocal(await api.uploadFile(file));
      this._push = undefined;
    });
  }

  async #onConnect(e: Event) {
    e.preventDefault();
    await this.#run("connect", async () => {
      this._session = await api.connect(
        this._site,
        this._clientId,
        this._clientSecret,
        this._insecure,
      );
      // the server has it now, don't keep it in the page.
      this._clientSecret = "";
      await this.#refreshSite();
    });
  }

  async #onDisconnect() {
    await this.#run("connect", async () => {
      this._session = await api.disconnect();
      this._check = undefined;
      this._siteInventory = undefined;
      this._siteMessages = [];
      this._upgradeMessages = undefined;
      this._import = undefined;
    });
  }

  async #onPush() {
    await this.#run("push", async () => {
      this._push = await api.push(this._version, this._replace);
      await this.#refreshSite();
    });
  }

  async #onAnalyse() {
    await this.#run("analyse", async () => {
      const result = await api.analyse();
      this._siteInventory = result.inventory;
      this._siteMessages = result.messages;
    });
  }

  async #onUpgrade() {
    const ok = window.confirm(
      `This backs up and replaces ${this._check?.lastestFolder} on the site with the upgraded files from ${this._check?.legacyFolderPath}. Continue?`,
    );
    if (!ok) return;

    await this.#run("upgrade", async () => {
      this._upgradeMessages = await api.upgrade();
    });
  }

  async #onImport() {
    await this.#run("import", async () => {
      await api.import();
      this._import = await api.importStatus();
    });
    this.#pollImport();
  }

  #pollImport() {
    window.clearInterval(this.#importTimer);
    this.#importTimer = window.setInterval(async () => {
      try {
        this._import = await api.importStatus();
        if (this._import.state !== "Running") {
          window.clearInterval(this.#importTimer);
        }
      } catch (e) {
        window.clearInterval(this.#importTimer);
        this._error = e instanceof Error ? e.message : String(e);
      }
    }, 2000);
  }

  render() {
    return html`
      <header>
        <h1>uSync Migrations</h1>
        <span class="site">
          ${this._session?.connected
            ? html`<uui-tag color="positive" look="primary">Connected</uui-tag>
                ${this._session.site}`
            : html`<uui-tag look="secondary">Not connected</uui-tag>`}
        </span>
      </header>

      <main>
        ${this._error
          ? html`<div class="error" role="alert">
              <strong>Something went wrong:</strong> ${this._error}
            </div>`
          : nothing}
        ${this.#renderFiles()} ${this.#renderConnect()} ${this.#renderPush()}
        ${this.#renderAnalyse()} ${this.#renderUpgrade()}
        ${this.#renderImport()}
      </main>
    `;
  }

  #step(number: number, title: string, enabled: boolean, content: unknown) {
    return html`<uui-box class=${enabled ? "" : "disabled"}>
      <div slot="headline" class="headline">
        <span class="number">${number}</span> ${title}
      </div>
      ${content}
    </uui-box>`;
  }

  #renderFiles() {
    const local = this._local;
    return this.#step(
      1,
      "The old site's uSync files",
      true,
      html`
        <p>
          In uSync on the old site (Umbraco 8 - 16), run a
          <strong>clean export</strong> of everything, then download the zip.
          Pick it here: it's checked on this machine, nothing is sent anywhere
          yet.
        </p>
        <div class="row">
          <input
            type="file"
            accept=".zip"
            aria-label="uSync export zip"
            @change=${this.#onFile}
          />
          ${this._busy === "file" ? html`<uui-loader></uui-loader>` : nothing}
        </div>
        ${local
          ? html`
              <p>
                <strong>${local.name}</strong>: uSync files in
                <code>${local.root || "(top of the zip)"}</code>, from
                ${local.version
                  ? local.version === 7
                    ? "Umbraco 7"
                    : local.version === 8
                      ? "Umbraco 8"
                      : `Umbraco 9 - 13 (uSync v${local.version})`
                  : "an unknown version"}.
              </p>
              ${local.version === 7
                ? html`<p class="danger">
                    These are Umbraco 7 files. This tool can't convert them: use
                    the v13 edition of uSync.Migrations to migrate them to
                    Umbraco 13 first, then export from that site.
                  </p>`
                : nothing}
              ${local.unreadable.length > 0
                ? html`<p class="warning">
                    ${local.unreadable.length} file(s) couldn't be read.
                  </p>`
                : nothing}
              <usync-inventory .inventory=${local.inventory}></usync-inventory>
            `
          : nothing}
      `,
    );
  }

  #renderConnect() {
    const session = this._session;
    return this.#step(
      2,
      "The new site",
      true,
      session?.connected
        ? html`
            <p>
              Connected to <strong>${session.site}</strong> as
              <code>${session.clientId}</code>
              ${session.fromEnvironment ? "(from the environment)" : nothing}.
            </p>
            ${this.#renderCheck()}
            <uui-button
              look="secondary"
              label="Disconnect"
              @click=${this.#onDisconnect}
            ></uui-button>
          `
        : html`
            <p>
              The new site needs Umbraco 17 with uSync and uSync.Migrations
              installed, and an <strong>API user</strong> in the Administrators
              group (Users &gt; API users &gt; create, then add client
              credentials). The secret stays in this tool's memory, it isn't
              saved.
            </p>
            <form class="form" @submit=${this.#onConnect}>
              <uui-label for="site">Site URL</uui-label>
              <uui-input
                id="site"
                placeholder="https://new-site.example"
                .value=${this._site}
                @input=${(e: Event) =>
                  (this._site = (e.target as HTMLInputElement).value)}
              ></uui-input>
              <uui-label for="client-id">Client id</uui-label>
              <uui-input
                id="client-id"
                placeholder="umbraco-back-office-..."
                .value=${this._clientId}
                @input=${(e: Event) =>
                  (this._clientId = (e.target as HTMLInputElement).value)}
              ></uui-input>
              <uui-label for="client-secret">Client secret</uui-label>
              <uui-input
                id="client-secret"
                type="password"
                autocomplete="off"
                .value=${this._clientSecret}
                @input=${(e: Event) =>
                  (this._clientSecret = (e.target as HTMLInputElement).value)}
              ></uui-input>
              <uui-checkbox
                label="Accept an untrusted certificate (local dev sites)"
                .checked=${this._insecure}
                @change=${(e: Event) =>
                  (this._insecure = (e.target as HTMLInputElement).checked)}
              ></uui-checkbox>
              <uui-button
                type="submit"
                look="primary"
                color="positive"
                label="Connect"
                .state=${this._busy === "connect" ? "waiting" : undefined}
              ></uui-button>
            </form>
          `,
    );
  }

  #renderCheck() {
    const check = this._check;
    if (!check) return nothing;
    return html`
      ${check.hasLegacyFolder
        ? html`<p>
            The site has legacy files in <code>${check.legacyFolderPath}</code>.
          </p>`
        : html`<p>The site has no legacy uSync files yet.</p>`}
      ${check.hasVersionSevenFolder
        ? html`<p class="warning">
            The site has a <code>uSync/data</code> (Umbraco 7) folder. Those
            files need the v13 edition of uSync.Migrations.
          </p>`
        : nothing}
      ${!check.hasDefaultFolderConfig
        ? html`<p class="danger">
            uSync on the site isn't using the default folders, so the files
            won't be found. Set the uSync folders back to the defaults.
          </p>`
        : nothing}
    `;
  }

  #renderPush() {
    const enabled =
      !!this._local && !!this._session?.connected && this._local.version !== 7;

    return this.#step(
      3,
      "Send the files to the new site",
      enabled,
      html`
        <p>
          Puts the uSync files into the new site's
          <code>uSync/v${this._version}</code> folder, ready to upgrade.
        </p>
        <div class="form">
          <uui-label for="version">The files came from</uui-label>
          <uui-select
            id="version"
            .options=${[
              {
                name: "Umbraco 9 - 13 (uSync/v9)",
                value: "9",
                selected: this._version === 9,
              },
              {
                name: "Umbraco 8 (uSync/v8)",
                value: "8",
                selected: this._version === 8,
              },
            ]}
            @change=${(e: Event) =>
              (this._version = Number((e.target as HTMLSelectElement).value))}
          ></uui-select>
          <uui-checkbox
            label="Replace (and back up) files already on the site for this version"
            .checked=${this._replace}
            @change=${(e: Event) =>
              (this._replace = (e.target as HTMLInputElement).checked)}
          ></uui-checkbox>
          <uui-button
            look="primary"
            color="positive"
            label="Send to site"
            .disabled=${!enabled}
            .state=${this._busy === "push" ? "waiting" : undefined}
            @click=${this.#onPush}
          ></uui-button>
        </div>
        ${this._push
          ? html`<p class=${this._push.success ? "positive" : "danger"}>
              ${this._push.message}
            </p>`
          : nothing}
      `,
    );
  }

  #renderAnalyse() {
    const enabled = !!this._check?.hasLegacyFolder;
    return this.#step(
      4,
      "Check the files against the site",
      enabled,
      html`
        <p>
          Shows which property editors the site can migrate, which import as
          they are, and which need attention.
        </p>
        <uui-button
          look="primary"
          color="positive"
          label="Analyse"
          .disabled=${!enabled}
          .state=${this._busy === "analyse" ? "waiting" : undefined}
          @click=${this.#onAnalyse}
        ></uui-button>
        ${this._siteInventory
          ? html`<usync-inventory
                .inventory=${this._siteInventory}
              ></usync-inventory>
              <h3>Messages</h3>
              <usync-messages .messages=${this._siteMessages}></usync-messages>`
          : nothing}
      `,
    );
  }

  #renderUpgrade() {
    const enabled = !!this._check?.hasLegacyFolder;
    return this.#step(
      5,
      "Upgrade",
      enabled,
      html`
        <p>
          Converts the files and copies them into
          <code>${this._check?.lastestFolder ?? "the site's uSync folder"}</code>
          on the site. What's in there now is backed up first.
        </p>
        <uui-button
          look="primary"
          color="warning"
          label="Upgrade"
          .disabled=${!enabled}
          .state=${this._busy === "upgrade" ? "waiting" : undefined}
          @click=${this.#onUpgrade}
        ></uui-button>
        ${this._upgradeMessages
          ? html`<p class="positive">Upgraded.</p>
              <usync-messages
                .messages=${this._upgradeMessages}
              ></usync-messages>`
          : nothing}
      `,
    );
  }

  #renderImport() {
    const status = this._import;
    const running = status?.state === "Running";
    const enabled = !!this._upgradeMessages && !running;

    return this.#step(
      6,
      "Import",
      !!this._upgradeMessages || (!!status && status.state !== "Idle"),
      html`
        <p>
          Imports the upgraded files into the site: settings (doctypes,
          datatypes) first, then content.
        </p>
        <uui-button
          look="primary"
          color="positive"
          label="Import"
          .disabled=${!enabled}
          .state=${running || this._busy === "import" ? "waiting" : undefined}
          @click=${this.#onImport}
        ></uui-button>
        ${this.#renderImportStatus()}
      `,
    );
  }

  #renderImportStatus() {
    const status = this._import;
    if (!status || status.state === "Idle") return nothing;

    if (status.state === "Running") {
      return html`<p>Importing: ${status.stage}</p>
        <uui-loader-bar></uui-loader-bar>`;
    }

    return html`
      <p class=${status.state === "Complete" ? "positive" : "danger"}>
        ${status.message} (${status.changes} changes, ${status.errors} errors)
      </p>
      ${status.errorItems && status.errorItems.length > 0
        ? html`<uui-table>
            <uui-table-head>
              <uui-table-head-cell>Type</uui-table-head-cell>
              <uui-table-head-cell>Item</uui-table-head-cell>
              <uui-table-head-cell>Problem</uui-table-head-cell>
            </uui-table-head>
            ${status.errorItems.map(
              (error) =>
                html`<uui-table-row>
                  <uui-table-cell>${error.itemType}</uui-table-cell>
                  <uui-table-cell>${error.name}</uui-table-cell>
                  <uui-table-cell>${error.message}</uui-table-cell>
                </uui-table-row>`,
            )}
          </uui-table>`
        : nothing}
      <p>
        Check the site. When you're happy, run a <strong>clean export</strong>
        in uSync on the new site, so the files on disk match it.
      </p>
    `;
  }

  static styles = css`
    :host {
      display: block;
      min-height: 100vh;
      background: var(--uui-color-background);
      color: var(--uui-color-text);
      font-family: var(--uui-font-family);
    }
    header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: var(--uui-size-4) var(--uui-size-8);
      background: var(--uui-color-header-surface);
      color: var(--uui-color-header-contrast);
    }
    header h1 {
      font-size: 1.2rem;
      margin: 0;
    }
    .site {
      display: flex;
      gap: var(--uui-size-2);
      align-items: center;
    }
    main {
      max-width: 1100px;
      margin: 0 auto;
      padding: var(--uui-size-8);
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-6);
    }
    uui-box.disabled {
      opacity: 0.6;
    }
    .headline {
      display: flex;
      align-items: center;
      gap: var(--uui-size-3);
      font-weight: bold;
    }
    .number {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 26px;
      height: 26px;
      border-radius: 50%;
      background: var(--uui-color-interactive);
      color: var(--uui-color-surface);
      font-size: 0.9em;
    }
    .form {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: var(--uui-size-3);
      max-width: 520px;
    }
    .form uui-input {
      width: 100%;
    }
    .row {
      display: flex;
      align-items: center;
      gap: var(--uui-size-3);
    }
    .error {
      padding: var(--uui-size-4);
      border-left: 4px solid var(--uui-color-danger);
      background: var(--uui-color-surface);
    }
    usync-inventory,
    usync-messages {
      margin-top: var(--uui-size-4);
    }
    .positive {
      color: var(--uui-color-positive-standalone);
    }
    .warning {
      color: var(--uui-color-warning-standalone);
    }
    .danger {
      color: var(--uui-color-danger-standalone);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "usync-migrate-app": AppElement;
  }
}
