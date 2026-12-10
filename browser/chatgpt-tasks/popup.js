"use strict";

const statusText = document.getElementById("status");
async function refresh(command) {
  try {
    const state = await chrome.runtime.sendMessage({ command });
    if (!state?.connected) statusText.textContent = "等待 GPT 娘桌宠连接。";
    else if (!state.page) statusText.textContent = "已连接桌宠。请打开并保留一个已登录的 ChatGPT 标签页。";
    else if (state.permission !== "granted")
      statusText.textContent = "已连接桌宠。请在 ChatGPT 开启任务推送，并允许网站通知。";
    else if (!state.worker) statusText.textContent = "正在等待 ChatGPT 注册网页推送。";
    else statusText.textContent = "已连接桌宠，正在监听此浏览器的 ChatGPT 任务推送。";
  } catch { statusText.textContent = "暂时无法查看连接状态。"; }
}
document.getElementById("open").addEventListener("click", () => refresh("open"));
refresh("status");
