"use strict";

const host = "com.gptgirl.mail";
const session = crypto.randomUUID();
const pending = new Map();
const notified = new Set();
let port;

function connect() {
  if (port) return;
  port = messenger.runtime.connectNative(host);
  const connection = port;
  connection.onDisconnect.addListener(() => {
    if (port !== connection) return;
    port = undefined;
    setTimeout(connect, 5000);
  });
  connection.onMessage.addListener(async packet => {
    if (packet.session !== session) return;
    if (packet.type === "seen") {
      pending.delete(packet.id);
    } else if (packet.type === "open" && notified.has(packet.id)) {
      try {
        const tab = await messenger.messageDisplay.open({messageId: packet.id, location: "tab", active: true});
        post({type: "opened", id: packet.id});
        await messenger.windows.update(tab.windowId, {focused: true}).catch(() => {});
      } catch {
        post({type: "unavailable", id: packet.id});
      }
    }
  });
  post({type: "ready"});
  for (const id of pending.keys()) sendArrival(id);
}

function post(packet) {
  if (port) port.postMessage({...packet, session});
}

function sendArrival(id) {
  post({type: "mail", id, source: pending.get(id)});
}

async function handleInbox(folder, page) {
  if (!folder.specialUse?.includes("inbox")) return;
  const account = await messenger.accounts.get(folder.accountId, false);
  const domains = account.identities.map(identity => identity.email.toLowerCase().split("@").pop());
  const isIhep = domains.some(domain => domain === "ihep.ac.cn" || domain === "mail.ihep.ac.cn");
  const source = isIhep ? "IHEP" : domains.includes("gmail.com") ? "Gmail" : null;
  if (!source) return;

  while (page) {
    for (const message of page.messages) {
      if (message.read || notified.has(message.id)) continue;
      notified.add(message.id);
      if (notified.size > 512) notified.delete(notified.values().next().value);
      pending.set(message.id, source);
      if (pending.size > 64) pending.delete(pending.keys().next().value);
      if (port) sendArrival(message.id);
    }
    page = page.id ? await messenger.messages.continueList(page.id) : null;
  }
}

messenger.messages.onNewMailReceived.addListener(async (folder, page) => {
  try { await handleInbox(folder, page); }
  catch (error) { console.warn("GPT Girl could not deliver a mail event.", error.name); }
});

connect();
