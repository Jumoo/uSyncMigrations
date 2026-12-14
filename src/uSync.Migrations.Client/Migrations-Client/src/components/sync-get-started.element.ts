import {
  css,
  customElement,
  html,
  nothing,
  property,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { SyncUpgradeCheckResponse } from "../api";
import "./sync-upload.element.js";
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

  constructor() {
    super();
    this.consumeContext(USYNC_MIGRATIONS_CONTEXT, (instance) => {
      this.#context = instance;
    });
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
    return html`<uui-box
      headline=${this.localize.term("usyncmigrations_uploadHeadline")}
    >
      <usync-migrations-upload></usync-migrations-upload>
    </uui-box>`;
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

      .ignored {
        display: flex;
        align-items: center;
        gap: var(--uui-size-3);
      }

      .warning-box {
        border-left: 4px solid var(--uui-color-warning);
      }

    `,
  ];
}

export default SyncMigrationGetStartedElement;
