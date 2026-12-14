import { LitElement, css, html, nothing } from "lit";
import { customElement, property } from "lit/decorators.js";
import type { EditorInventoryItem, EditorStatus, Inventory } from "./api";

const labels: Record<EditorStatus, string> = {
  Safe: "As is",
  Converted: "Converted",
  Updated: "Updated",
  NeedsV13Edition: "Needs v13 edition",
  Unknown: "Unknown",
  Unchecked: "Not checked",
};

const details: Partial<Record<EditorStatus, string>> = {
  Safe: "Imports without changes",
  NeedsV13Edition: "Migrate to Umbraco 13 with the v13 edition of uSync.Migrations first",
  Unknown: "No migrator, and not installed on the site",
  Unchecked: "Connect to the new site and analyse to check",
};

const colours: Record<EditorStatus, string> = {
  Safe: "default",
  Converted: "positive",
  Updated: "positive",
  NeedsV13Edition: "danger",
  Unknown: "warning",
  Unchecked: "default",
};

/**
 *  the items and property editors in a set of uSync files.
 *  (the same view as the backoffice Migrate tab)
 */
@customElement("usync-inventory")
export class InventoryElement extends LitElement {
  @property({ type: Object })
  inventory?: Inventory;

  render() {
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
      ${this.#summary()}
      <uui-table>
        <uui-table-head>
          <uui-table-head-cell>Property editor</uui-table-head-cell>
          <uui-table-head-cell>Migration</uui-table-head-cell>
          <uui-table-head-cell>Used by</uui-table-head-cell>
          <uui-table-head-cell>Details</uui-table-head-cell>
        </uui-table-head>
        ${this.inventory.editors.map((editor) => this.#row(editor))}
      </uui-table>
    `;
  }

  #summary() {
    const editors = this.inventory?.editors ?? [];
    const count = (status: EditorStatus) =>
      editors.filter((x) => x.status === status).length;

    const lines = [];
    if (count("NeedsV13Edition") > 0)
      lines.push(
        html`<p class="danger">
          ${count("NeedsV13Edition")} editor(s) can only be migrated by the v13
          edition of uSync.Migrations. Migrate to Umbraco 13 with that first.
        </p>`,
      );
    if (count("Unknown") > 0)
      lines.push(
        html`<p class="warning">
          ${count("Unknown")} editor(s) have no migrator and aren't installed on
          the site. Install the package that provides them, or their values may
          not import.
        </p>`,
      );
    if (count("Unchecked") > 0)
      lines.push(
        html`<p class="muted">
          ${count("Unchecked")} editor(s) haven't been checked against the new
          site yet.
        </p>`,
      );
    if (lines.length === 0)
      lines.push(
        html`<p class="positive">
          Every property editor has a migrator, or will import as it is.
        </p>`,
      );
    return lines;
  }

  #row(editor: EditorInventoryItem) {
    return html`<uui-table-row>
      <uui-table-cell>
        <div class="editor">
          <strong>${editor.editorAlias}</strong>
          <small>${editor.dataTypes.join(", ")}</small>
        </div>
      </uui-table-cell>
      <uui-table-cell>
        <uui-tag color=${colours[editor.status]} look="primary"
          >${labels[editor.status]}</uui-tag
        >
      </uui-table-cell>
      <uui-table-cell
        >${editor.dataTypes.length} datatypes,
        ${editor.propertyCount} properties</uui-table-cell
      >
      <uui-table-cell>
        ${editor.status === "Converted"
          ? html`→ <code>${editor.targetEditorAlias}</code>
              <small>(${editor.migrator})</small>`
          : editor.status === "Updated"
            ? html`<small>${editor.migrator}</small>`
            : details[editor.status]}
      </uui-table-cell>
    </uui-table-row>`;
  }

  static styles = css`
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
      font-size: 1.4em;
      font-weight: bold;
    }
    .editor {
      display: flex;
      flex-direction: column;
    }
    small,
    .muted {
      color: var(--uui-color-text-alt);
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
    "usync-inventory": InventoryElement;
  }
}
