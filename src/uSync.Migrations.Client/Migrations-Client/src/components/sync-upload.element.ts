import {
  css,
  customElement,
  html,
  nothing,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { SyncLegacyUploadResult } from "../api";
import { USYNC_MIGRATIONS_CONTEXT } from "../context/types";
import SyncMigrationContext from "../context/migration-context";

/**
 *  upload a uSync zip from the old site into this site's legacy folder.
 *
 *  used on the get started screen (no legacy files yet), and on the main
 *  screen to swap the files that are there for a newer export.
 *
 *  fires `file-change` when a zip is picked, and `uploaded` when the upload worked.
 *  set `hide-button` and call `upload()` to put the button somewhere else (a modal's actions).
 */
@customElement("usync-migrations-upload")
export class SyncMigrationUploadElement extends UmbLitElement {
  #context?: SyncMigrationContext;

  /** start with "replace" ticked */
  @property({ type: Boolean })
  replace = false;

  /** leave out the upload button (the host calls `upload()`) */
  @property({ type: Boolean, attribute: "hide-button" })
  hideButton = false;

  get hasFile() {
    return !!this._file;
  }

  @state()
  private _file?: File;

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
    this.dispatchEvent(new CustomEvent("file-change", { bubbles: true, composed: true }));
  }

  /**
   *  upload the picked zip, the result is also shown under the form.
   */
  async upload() {
    if (!this._file) return undefined;

    // the site works out which version of uSync the files came from.
    this._working = true;
    this._result =
      (await this.#context?.upload(this._file, this.replace)) ?? undefined;
    this._working = false;

    if (this._result?.success) {
      this.dispatchEvent(
        new CustomEvent("uploaded", {
          detail: this._result,
          bubbles: true,
          composed: true,
        }),
      );
    }

    return this._result;
  }

  protected override render() {
    return html`<div class="form">
      <uui-label for="zip"
        >${this.localize.term("usyncmigrations_uploadFile")}</uui-label
      >
      <input id="zip" type="file" accept=".zip" @change=${this.#onFileChange} />
      <uui-checkbox
        label=${this.localize.term("usyncmigrations_uploadReplace")}
        .checked=${this.replace}
        @change=${(e: Event) =>
          (this.replace = (e.target as HTMLInputElement).checked)}
      ></uui-checkbox>
      ${this.hideButton
        ? nothing
        : html`<uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("usyncmigrations_uploadButton")}
            .disabled=${!this._file}
            .state=${this._working ? "waiting" : undefined}
            @click=${() => this.upload()}
          ></uui-button>`}
      ${this.#renderResult()}
    </div>`;
  }

  #renderResult() {
    if (!this._result) return nothing;
    return html`<p class=${this._result.success ? "positive" : "danger"}>
      ${this._result.message}
    </p>`;
  }

  static override styles = [
    css`
      .form {
        display: flex;
        flex-direction: column;
        align-items: flex-start;
        gap: var(--uui-size-3);
      }

      .positive {
        color: var(--uui-color-positive-standalone);
      }

      .danger {
        color: var(--uui-color-danger-standalone);
      }
    `,
  ];
}

export default SyncMigrationUploadElement;

declare global {
  interface HTMLElementTagNameMap {
    "usync-migrations-upload": SyncMigrationUploadElement;
  }
}
