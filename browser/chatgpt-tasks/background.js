"use strict";

const host = "com.gptgirl.chat_tasks";
const schedules = "https://chatgpt.com/schedules";
const watch = "chatgpt-task-push";
let nativePort;
let fastTimer;
let scanning = false;
let storageWork = Promise.resolve();
let status = { connected: false, page: false, permission: "unknown", worker: false };

function changeStorage(operation) {
  const result = storageWork.then(operation);
  storageWork = result.catch(() => {});
  return result;
}

function forget(token) {
  return changeStorage(async () => {
    const { pending = [] } = await chrome.storage.local.get("pending");
    await chrome.storage.local.set({ pending: pending.filter(item => item.id !== token) });
  });
}

function chatLink(value) {
  if (!value || typeof value !== "string" || value.length > 2048 || /[\x00-\x20\\]/.test(value)) return null;
  let target;
  try { target = new URL(value, "https://chatgpt.com"); } catch { return null; }
  if (target.origin !== "https://chatgpt.com" || target.username || target.password) return null;
  if (target.href === schedules) return schedules;
  const matched = /^\/(?:g\/g-(?:p-)?[a-z\d_-]{6,100}\/)?c\/[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}\/?$/i;
  if (!matched.test(target.pathname)) return null;
  const cleaned = new URL(target.pathname.replace(/\/$/, ""), "https://chatgpt.com");
  for (const [key, content] of target.searchParams) {
    if (["message_id", "messageId", "workspace_id", "task_id"].includes(key) && /^[a-z\d_-]{1,100}$/i.test(content))
      cleaned.searchParams.set(key, content);
  }
  return cleaned.href;
}

async function readChatGptPushes() {
  const permission = Notification.permission;
  if (permission !== "granted" || !navigator.serviceWorker)
    return { permission, worker: false, updates: [] };

  const registrations = await navigator.serviceWorker.getRegistrations();
  const notifications = (await Promise.all(registrations.map(registration =>
    registration.getNotifications().catch(() => [])
  ))).flat();

  const updates = [];
  const taskName = /(?:^|[\s:_-])(?:scheduled[-_ ]?)?(?:task|schedule)(?:s|[-_ ]?(?:update|completed|complete|trigger|notification|run))?(?:$|[\s:_-])|定时任务|任务更新|予定されたタスク/i;
  for (const notification of notifications) {
    let data = notification.data;
    if (typeof data === "string" && data.length <= 16384) {
      try { data = JSON.parse(data); } catch {}
    }
    const values = [data];
    const candidates = [];
    let isTask = taskName.test(notification.tag || "") ||
      /^\s*(?:\[?task (?:update|complete|completed)\]?|scheduled task|定时任务|任务更新)/i.test(notification.title || "") ||
      /^\s*(?:task update from chatgpt|你的定时任务|ChatGPT 定时任务)/i.test(notification.body || "");
    for (let i = 0; i < values.length && i < 30; i++) {
      const value = values[i];
      if (!value || typeof value !== "object") continue;
      for (const [key, item] of Object.entries(value).slice(0, 40)) {
        const field = key.replace(/[_-]/g, "").toLowerCase();
        if (typeof item === "object" && item != null) {
          if (values.length < 30) values.push(item);
          if (/^(task|scheduledtask|schedule)$/.test(field)) isTask = true;
        } else if (typeof item === "string") {
          if (/^(type|kind|category|notificationtype|event|tag)$/.test(field) && taskName.test(item)) isTask = true;
          if (/^(taskid|scheduledtaskid|scheduleid|taskrunid)$/.test(field) && item) isTask = true;
          if (/^(url|href|link|target|targeturl|deeplink|conversationurl|clickaction|clickurl)$/.test(field) && item.length <= 2048)
            candidates.push(item);
          if (/^(conversationid|threadid)$/.test(field) && /^[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i.test(item))
            candidates.push("/c/" + item);
        }
      }
    }
    if (!isTask) continue;
    const stamp = Number(notification.timestamp) || 0;
    const signature = [notification.tag, notification.title, notification.body, stamp, ...candidates].join("\n");
    const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(signature));
    const id = Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, "0")).join("");
    updates.push({ id, stamp, candidates });
  }
  return { permission, worker: registrations.length > 0, updates };
}

function deliver(record) {
  if (!nativePort) return;
  try { nativePort.postMessage({ type: "task", token: record.id, url: record.link }); } catch {}
}

function connect() {
  if (nativePort) return;
  const port = chrome.runtime.connectNative(host);
  nativePort = port;
  port.onDisconnect.addListener(() => {
    // Read the browser error to clear it, without logging local path details.
    void chrome.runtime.lastError;
    if (nativePort !== port) return;
    nativePort = undefined;
    status.connected = false;
    clearInterval(fastTimer);
  });
  port.onMessage.addListener(async packet => {
    if (packet.type === "ready") {
      status.connected = true;
      const { pending = [] } = await chrome.storage.local.get("pending");
      for (const item of pending) deliver(item);
    } else if (packet.type === "openTask" && /^[\da-f]{64}$/.test(packet.token || "")) {
      const link = chatLink(packet.url);
      if (!link) return;
      try {
        const tab = await chrome.tabs.create({ url: link, active: true });
        port.postMessage({ type: "openedTask", token: packet.token });
        if (tab.windowId != null) await chrome.windows.update(tab.windowId, { focused: true }).catch(() => {});
      } catch {
        try { port.postMessage({ type: "openTaskFailed", token: packet.token }); } catch {}
        return;
      }
      await forget(packet.token);
    } else if (packet.type === "forgetTask" && /^[\da-f]{64}$/.test(packet.token || "")) {
      await forget(packet.token);
    }
  });
  try { port.postMessage({ type: "ready" }); } catch {}
  fastTimer = setInterval(scan, 2500);
}

async function scan() {
  if (scanning) return;
  scanning = true;
  try {
    const tabs = await chrome.tabs.query({ url: "https://chatgpt.com/*" });
    status.page = tabs.length > 0;
    status.permission = "unknown";
    status.worker = false;
    if (!tabs.length) return;
    for (const tab of tabs) {
      if (tab.discarded) continue;
      let found;
      try {
        [{ result: found }] = await chrome.scripting.executeScript({
          target: { tabId: tab.id }, world: "MAIN", func: readChatGptPushes
        });
      } catch { continue; }
      if (!found) continue;
      status.permission = found.permission;
      status.worker = found.worker;
      if (!found.worker) continue;
      const fresh = await changeStorage(async () => {
        const state = await chrome.storage.local.get(["started", "seen", "pending"]);
        const started = state.started || Date.now();
        const seen = new Set(state.seen || []);
        const pending = state.pending || [];
        const records = [];
        for (const update of found.updates) {
          if (seen.has(update.id) || (update.stamp && update.stamp < started - 5000)) continue;
          const linked = update.candidates.map(chatLink).find(link => link && link !== schedules);
          const record = { id: update.id, link: linked || schedules };
          seen.add(record.id);
          pending.push(record);
          records.push(record);
        }
        await chrome.storage.local.set({ started, seen: [...seen].slice(-512), pending: pending.slice(-64) });
        return records;
      });
      for (const record of fresh) deliver(record);
      break;
    }
  } catch {
    // A temporarily unloaded tab or browser restart is handled on the next polling cycle.
  } finally {
    scanning = false;
  }
}

function start() {
  chrome.alarms.create(watch, { periodInMinutes: 0.5 });
  connect();
  scan();
}
chrome.alarms.onAlarm.addListener(alarm => { if (alarm.name === watch) { connect(); scan(); } });
chrome.runtime.onStartup.addListener(start);
chrome.runtime.onInstalled.addListener(start);
chrome.runtime.onMessage.addListener((message, _, respond) => {
  if (message.command === "status") {
    connect();
    scan().finally(() => respond(status));
    return true;
  }
  if (message.command === "open") {
    chrome.tabs.query({ url: "https://chatgpt.com/*" }).then(async ([tab]) => {
      if (tab) {
        await chrome.tabs.update(tab.id, { active: true });
        await chrome.windows.update(tab.windowId, { focused: true });
      } else await chrome.tabs.create({ url: schedules, pinned: true });
      return scan();
    }).then(() => respond(status), () => respond(status));
    return true;
  }
});
