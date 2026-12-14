import {
  css,
  customElement,
  html,
  property,
  query,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  UmbModalContext,
  UmbModalExtensionElement,
} from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UploadModalData, UploadModalResult } from "./token";
import type { SyncMigrationUploadElement } from "../components/sync-upload.element";
import "../components/sync-upload.element.js";

/**
 *  sidebar for uploading a newer uSync zip over the legacy files already on the site.
 */
@customElement("usync-migration-upload-modal")
export class MigrationUploadModalElement
  extends UmbLitElement
  implements UmbModalExtensionElement<UploadModalData, UploadModalResult>
{
  @property({ attribute: false })
  modalContext?: UmbModalContext<UploadModalData, UploadModalResult>;

  @property({ attribute: false })
  data?: UploadModalData;

  @query("usync-migrations-upload")
  private _upload?: SyncMigrationUploadElement;

  @state()
  private _hasFile = false;

  @state()
  private _working = false;

  async #onUpload() {
    this._working = true;
    const result = await this._upload?.upload();
    this._working = false;

    if (result?.success) {
      this.modalContext?.setValue({ result });
      this.modalContext?.submit();
    }
  }

  #onClose() {
    this.modalContext?.reject();
  }

  override render() {
    return html`
      <umb-body-layout
        .headline=${this.localize.term("usyncmigrations_uploadNewHeadline")}
      >
        <uui-box>
          <umb-localize
            key="usyncmigrations_uploadNewDescription"
            .args=${[this.data?.legacyFolderPath]}
          ></umb-localize>
          <usync-migrations-upload
            replace
            hide-button
            @file-change=${() => (this._hasFile = !!this._upload?.hasFile)}
          ></usync-migrations-upload>
        </uui-box>
        <div slot="actions">
          <uui-button
            label=${this.localize.term("general_close")}
            @click=${this.#onClose}
          ></uui-button>
          <uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("usyncmigrations_uploadButton")}
            .disabled=${!this._hasFile || this._working}
            .state=${this._working ? "waiting" : undefined}
            @click=${this.#onUpload}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      usync-migrations-upload {
        margin-top: var(--uui-size-4);
        display: block;
      }
    `,
  ];
}

export default MigrationUploadModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "usync-migration-upload-modal": MigrationUploadModalElement;
  }
}
