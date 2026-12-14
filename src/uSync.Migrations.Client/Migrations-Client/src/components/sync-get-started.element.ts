import {
  css,
  customElement,
  html,
  nothing,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { SyncLegacyUploadResult, SyncUpgradeCheckResponse } from "../api";
import { USYNC_MIGRATIONS_CONTEXT } from "../context/types";
import SyncMigrationContext from "../context/migration-context";

/**
 *  what people see when there are no legacy files on the site yet,
 *  how to get them here, and an upload so they don't have to copy folders about.
 */
@customElement("usync-migrations-get-started")
export class SyncMigrationGetStartedElement extends UmbLitElement {
  #context?: SyncMigrationContext;

  @property({ type: Object })
  legacy?: SyncUpgradeCheckResponse;

  @state()
  private _file?: File;

  @state()
  private _sourceVersion = 9;

  @state()
  private _replace = false;

  @state()
  private _working = false;

  @state()
  private _result?: SyncLegacyUploadResult;

  constructor() {
    super();
    this.consumeContext(USYNC_MIGRATIONS_CONTEXT, (instance) => {
      this.#context = instance;
    });
  }

  #onFileChange(e: Event) {
    const input = e.target as HTMLInputElement;
    this._file = input.files?.[0];
    this._result = undefined;
  }

  #onVersionChange(e: Event) {
    this._sourceVersion = Number((e.target as HTMLSelectElement).value);
    this._result = undefined;
  }

  async #onUpload() {
    if (!this._file || this._sourceVersion < 8) return;

    this._working = true;
    this._result =
      (await this.#context?.upload(
        this._file,
        this._sourceVersion,
        this._replace,
      )) ?? undefined;
    this._working = false;
  }

  async #onRestore(folder: string) {
    const version = Number(folder.split("/v").pop());
    if (!Number.isNaN(version)) {
      await this.#context?.restore(version);
    }
  }

  protected override render() {
    return html`
      ${this.#renderFolderConfigWarning()} ${this.#renderVersionSeven()}
      <uui-box
        headline=${this.localize.term("usyncmigrations_getStartedHeadline")}
      >
        <p>${this.localize.term("usyncmigrations_getStartedIntro")}</p>
        <ol class="steps">
          <li>
            <umb-localize
              key="usyncmigrations_stepExport"
            ></umb-localize>
          </li>
          <li>
            <umb-localize key="usyncmigrations_stepBring"></umb-localize>
          </li>
          <li>
            <umb-localize key="usyncmigrations_stepAnalyse"></umb-localize>
          </li>
          <li>
            <umb-localize
              key="usyncmigrations_stepUpgrade"
              .args=${[this.legacy?.lastestFolder]}
            ></umb-localize>
          </li>
          <li>
            <umb-localize key="usyncmigrations_stepImport"></umb-localize>
          </li>
          <li>
            <umb-localize key="usyncmigrations_stepExportClean"></umb-localize>
          </li>
        </ol>
      </uui-box>

      <div class="two-boxes">
        ${this.#renderUpload()} ${this.#renderCopy()}
      </div>

      ${this.#renderIgnored()}
    `;
  }

  #renderUpload() {
    const isSeven = this._sourceVersion < 8;

    return html`<uui-box
      headline=${this.localize.term("usyncmigrations_uploadHeadline")}
    >
      <div class="form">
        <uui-label for="source-version"
          >${this.localize.term("usyncmigrations_uploadVersion")}</uui-label
        >
        <uui-select
          id="source-version"
          .options=${[
            {
              name: this.localize.term("usyncmigrations_uploadVersion9"),
              value: "9",
              selected: this._sourceVersion === 9,
            },
            {
              name: this.localize.term("usyncmigrations_uploadVersion8"),
              value: "8",
              selected: this._sourceVersion === 8,
            },
            {
              name: this.localize.term("usyncmigrations_uploadVersion7"),
              value: "7",
              selected: this._sourceVersion === 7,
            },
          ]}
          @change=${this.#onVersionChange}
        ></uui-select>

        ${isSeven
          ? html`<p class="warning">
              <umb-localize
                key="usyncmigrations_versionSevenDescription"
              ></umb-localize>
            </p>`
          : html`
              <uui-label for="zip"
                >${this.localize.term("usyncmigrations_uploadFile")}</uui-label
              >
              <input
                id="zip"
                type="file"
                accept=".zip"
                @change=${this.#onFileChange}
              />
              <uui-checkbox
                label=${this.localize.term("usyncmigrations_uploadReplace")}
                .checked=${this._replace}
                @change=${(e: Event) =>
                  (this._replace = (e.target as HTMLInputElement).checked)}
              ></uui-checkbox>
              <uui-button
                look="primary"
                color="positive"
                label=${this.localize.term("usyncmigrations_uploadButton")}
                .disabled=${!this._file}
                .state=${this._working ? "waiting" : undefined}
                @click=${this.#onUpload}
              ></uui-button>
            `}
        ${this.#renderResult()}
      </div>
    </uui-box>`;
  }

  #renderResult() {
    if (!this._result) return nothing;
    return html`<p class=${this._result.success ? "positive" : "danger"}>
      ${this._result.message}
    </p>`;
  }

  #renderCopy() {
    return html`<uui-box
      headline=${this.localize.term("usyncmigrations_copyHeadline")}
    >
      <umb-localize key="usyncmigrations_copyDescription"></umb-localize>
      <uui-button
        look="secondary"
        label=${this.localize.term("usyncmigrations_copyCheckAgain")}
        @click=${() => this.#context?.checkForLegacyAsync()}
      ></uui-button>
    </uui-box>`;
  }

  #renderIgnored() {
    const ignored = this.legacy?.ignoredFolders ?? [];
    if (ignored.length === 0) return nothing;

    return html`<uui-box
      headline=${this.localize.term("usyncmigrations_ignoredHeadline")}
    >
      <p>${this.localize.term("usyncmigrations_ignoredDescription")}</p>
      ${ignored.map(
        (folder) =>
          html`<div class="ignored">
            <code>${folder}</code>
            <uui-button
              compact
              look="secondary"
              label=${this.localize.term("usyncmigrations_ignoredRestore")}
              @click=${() => this.#onRestore(folder)}
            ></uui-button>
          </div>`,
      )}
    </uui-box>`;
  }

  #renderFolderConfigWarning() {
    if (this.legacy?.hasDefaultFolderConfig !== false) return nothing;
    return html`<uui-box class="warning-box">
      <umb-localize key="usyncmigrations_customFolders"></umb-localize>
    </uui-box>`;
  }

  #renderVersionSeven() {
    if (!this.legacy?.hasVersionSevenFolder) return nothing;
    return html`<uui-box
      class="warning-box"
      headline=${this.localize.term("usyncmigrations_versionSevenHeadline")}
    >
      <umb-localize key="usyncmigrations_versionSevenDescription"></umb-localize>
    </uui-box>`;
  }

  static override styles = [
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-5);
      }

      .two-boxes {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
        gap: var(--uui-size-4);
      }

      .steps li {
        margin-bottom: var(--uui-size-2);
      }

      .form {
        display: flex;
        flex-direction: column;
        align-items: flex-start;
        gap: var(--uui-size-3);
      }

      .ignored {
        display: flex;
        align-items: center;
        gap: var(--uui-size-3);
      }

      .warning-box {
        border-left: 4px solid var(--uui-color-warning);
      }

      .positive {
        color: var(--uui-color-positive-standalone);
      }

      .danger,
      .warning {
        color: var(--uui-color-danger-standalone);
      }
    `,
  ];
}

export default SyncMigrationGetStartedElement;
