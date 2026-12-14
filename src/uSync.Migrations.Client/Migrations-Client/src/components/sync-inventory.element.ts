import {
  css,
  customElement,
  html,
  nothing,
  property,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  SyncEditorInventoryItem,
  SyncEditorMigrationStatus,
  SyncMigrationInventory,
} from "../api";

/**
 *  shows what is in the legacy folder, and what we think will happen
 *  to each property editor when it's migrated.
 */
@customElement("usync-migrations-inventory")
export class SyncMigrationInventoryElement extends UmbLitElement {
  @property({ type: Object })
  inventory?: SyncMigrationInventory;

  protected override render() {
    if (!this.inventory) return nothing;

    return html`
      <div class="counts">
        ${this.inventory.items.map(
          (item) =>
            html`<div class="count">
              <span class="number">${item.count}</span>
              <span>${item.itemType}</span>
            </div>`,
        )}
      </div>
      ${this.#renderSummary()}
      <uui-table>
        <uui-table-head>
          <uui-table-head-cell
            >${this.localize.term(
              "usyncmigrations_inventoryEditor",
            )}</uui-table-head-cell
          >
          <uui-table-head-cell
            >${this.localize.term(
              "usyncmigrations_inventoryStatus",
            )}</uui-table-head-cell
          >
          <uui-table-head-cell
            >${this.localize.term(
              "usyncmigrations_inventoryUsage",
            )}</uui-table-head-cell
          >
          <uui-table-head-cell
            >${this.localize.term(
              "usyncmigrations_inventoryDetail",
            )}</uui-table-head-cell
          >
        </uui-table-head>
        ${this.inventory.editors.map((editor) => this.#renderEditor(editor))}
      </uui-table>
    `;
  }

  #renderSummary() {
    const editors = this.inventory?.editors ?? [];
    const needsV13 = editors.filter((x) => x.status === "NeedsV13Edition");
    const unknown = editors.filter((x) => x.status === "Unknown");

    if (needsV13.length === 0 && unknown.length === 0) {
      return html`<p class="summary positive">
        <umb-icon name="icon-check"></umb-icon>
        ${this.localize.term("usyncmigrations_inventoryAllGood")}
      </p>`;
    }

    return html`
      ${needsV13.length > 0
        ? html`<p class="summary danger">
            <umb-icon name="icon-alert"></umb-icon>
            ${this.localize.term(
              "usyncmigrations_inventoryNeedsV13",
              needsV13.length,
            )}
          </p>`
        : nothing}
      ${unknown.length > 0
        ? html`<p class="summary warning">
            <umb-icon name="icon-alert"></umb-icon>
            ${this.localize.term(
              "usyncmigrations_inventoryUnknown",
              unknown.length,
            )}
          </p>`
        : nothing}
    `;
  }

  #renderEditor(editor: SyncEditorInventoryItem) {
    return html`<uui-table-row>
      <uui-table-cell>
        <div class="editor">
          <strong>${editor.editorAlias}</strong>
          <small>${editor.dataTypes.join(", ")}</small>
        </div>
      </uui-table-cell>
      <uui-table-cell>${this.#renderStatus(editor.status)}</uui-table-cell>
      <uui-table-cell>
        ${this.localize.term(
          "usyncmigrations_inventoryUsageValue",
          editor.dataTypes.length,
          editor.propertyCount,
        )}
      </uui-table-cell>
      <uui-table-cell>${this.#renderDetail(editor)}</uui-table-cell>
    </uui-table-row>`;
  }

  #renderStatus(status: SyncEditorMigrationStatus) {
    const color = (() => {
      switch (status) {
        case "NeedsV13Edition":
          return "danger";
        case "Unknown":
          return "warning";
        case "Converted":
        case "Updated":
          return "positive";
        default:
          return "default";
      }
    })();

    return html`<uui-tag color=${color} look="primary"
      >${this.localize.term(`usyncmigrations_status${status}`)}</uui-tag
    >`;
  }

  #renderDetail(editor: SyncEditorInventoryItem) {
    switch (editor.status) {
      case "Converted":
        return html`→ <code>${editor.targetEditorAlias}</code>
          <small>(${editor.migrator})</small>`;
      case "Updated":
        return html`<small>${editor.migrator}</small>`;
      default:
        return this.localize.term(
          `usyncmigrations_statusDetail${editor.status}`,
        );
    }
  }

  static override styles = [
    css`
      :host {
        display: block;
      }

      .counts {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-3);
        margin-bottom: var(--uui-size-4);
      }

      .count {
        display: flex;
        flex-direction: column;
        align-items: center;
        min-width: 90px;
        padding: var(--uui-size-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }

      .count .number {
        font-size: var(--uui-type-h4-size);
        font-weight: bold;
      }

      .summary {
        display: flex;
        align-items: center;
        gap: var(--uui-size-2);
      }

      .summary.positive {
        color: var(--uui-color-positive-standalone);
      }

      .summary.warning {
        color: var(--uui-color-warning-standalone);
      }

      .summary.danger {
        color: var(--uui-color-danger-standalone);
      }

      .editor {
        display: flex;
        flex-direction: column;
      }

      .editor small {
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

export default SyncMigrationInventoryElement;
