import { LitElement, css, html, nothing } from "lit";
import { customElement, property } from "lit/decorators.js";
import type { UpgradeMessage } from "./api";

/**
 *  messages from the site's analyse and upgrade steps.
 */
@customElement("usync-messages")
export class MessagesElement extends LitElement {
  @property({ type: Array })
  messages: UpgradeMessage[] = [];

  render() {
    const shown = this.messages.filter((x) => x.status !== "Success");
    if (shown.length === 0) return nothing;

    return html`${shown.map(
      (message) =>
        html`<div class="message ${message.status.toLowerCase()}">
          <uui-tag
            look="secondary"
            color=${message.status === "Error"
              ? "danger"
              : message.status === "Warning"
                ? "warning"
                : "default"}
            >${message.status}</uui-tag
          >
          <strong>${message.fileName}</strong>
          <span>${message.message}</span>
        </div>`,
    )}`;
  }

  static styles = css`
    .message {
      display: grid;
      grid-template-columns: 90px 2fr 3fr;
      gap: var(--uui-size-3);
      align-items: center;
      padding: var(--uui-size-2) 0;
      border-bottom: 1px solid var(--uui-color-border);
      word-break: break-word;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "usync-messages": MessagesElement;
  }
}
