// POS demo arayüzü: cihaz seçimi, tutar girişi ve cihazdan gelen canlı durum.

let selectedDevice = null;
let amountCents = 0;
let running = false;

const $ = (id) => document.getElementById(id);
const money = (cents) => (cents / 100).toLocaleString("tr-TR", { minimumFractionDigits: 2 }) + " €";

// ------------------------------------------------------------ cihaz listesi

fetch("/devices").then((response) => response.json()).then((devices) => {
  const list = $("devices");
  devices.forEach((device, index) => {
    const button = document.createElement("button");
    button.className = "dev";
    button.style.setProperty("--dev", device.accent);
    button.innerHTML = `<span class="dev__name">${device.name}</span>`
      + `<span class="dev__meta">${device.vendor} · ${device.transport}</span>`
      + `<span class="dev__meta">${device.statusStyle}</span>`;
    button.onclick = () => selectDevice(device, button);
    list.appendChild(button);
    if (index === 0) selectDevice(device, button);
  });
});

function selectDevice(device, button) {
  selectedDevice = device;
  document.querySelectorAll(".dev").forEach((element) => element.classList.remove("is-on"));
  button.classList.add("is-on");
  document.documentElement.style.setProperty("--accent", device.accent);
  $("transport").textContent = device.transport;
}

// ------------------------------------------------------------- tutar girişi

const keys = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "⌫"];
keys.forEach((key) => {
  const button = document.createElement("button");
  button.textContent = key;
  button.onclick = () => pressKey(key);
  $("keypad").appendChild(button);
});

function pressKey(key) {
  if (key === "C") amountCents = 0;
  else if (key === "⌫") amountCents = Math.floor(amountCents / 10);
  else if (amountCents < 100000000) amountCents = amountCents * 10 + Number(key);
  renderAmount();
}

document.querySelectorAll("[data-quick]").forEach((button) => {
  button.onclick = () => {
    amountCents = Math.round(Number(button.dataset.quick) * 100);
    renderAmount();
  };
});

function renderAmount() {
  $("amountDisplay").textContent = money(amountCents);
  $("btnPay").disabled = running || amountCents === 0;
}

// ---------------------------------------------------------------- işlemler

$("btnPay").onclick = async () => {
  if (!selectedDevice || amountCents === 0) return;
  const response = await fetch("/pay", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ device: selectedDevice.kind, amount: amountCents / 100 }),
  });
  if (!response.ok) {
    const error = await response.json().catch(() => ({ error: "İstek reddedildi" }));
    setBanner(error.error, "error");
  }
};

$("btnCancel").onclick = () => fetch("/cancel", { method: "POST" });

// ------------------------------------------------------------- olay akışı

const feed = new EventSource("/events");
feed.onopen = () => $("feedDot").classList.add("is-live");
feed.onerror = () => $("feedDot").classList.remove("is-live");
feed.onmessage = (event) => {
  const message = JSON.parse(event.data);
  if (message.type === "state") onState(message);
  else if (message.type === "log") appendLog(message);
};

function onState(state) {
  running = state.phase === "running";
  $("btnPay").disabled = running || amountCents === 0;
  $("btnCancel").disabled = !running;

  $("deviceStatus").textContent = state.status || (running ? "…" : "—");
  $("vRequested").textContent = money(state.requested);
  $("vInserted").textContent = money(state.inserted);
  $("vChange").textContent = money(state.dispensed);
  $("vShort").textContent = money(state.notDispensed);

  const ratio = state.requested > 0 ? Math.min(1, state.inserted / state.requested) : 0;
  $("progress").style.width = (ratio * 100).toFixed(0) + "%";

  if (running) {
    setBanner(`${state.name} — işlem sürüyor`, "running");
    return;
  }

  if (state.outcome === "success") {
    const short = state.notDispensed > 0
      ? ` · ${money(state.notDispensed)} verilemedi, elden verin`
      : "";
    setBanner(`ÖDEME ALINDI — ${money(state.inserted)} alındı, ${money(state.dispensed)} para üstü${short}`,
      state.notDispensed > 0 ? "cancelled" : "success");
  } else if (state.outcome === "cancelled") {
    setBanner("İŞLEM İPTAL EDİLDİ" + (state.detail ? ` — ${state.detail}` : ""), "cancelled");
  } else if (state.outcome === "error") {
    setBanner("HATA" + (state.detail ? ` — ${state.detail}` : ""), "error");
  }
}

function setBanner(text, kind) {
  const banner = $("banner");
  banner.textContent = text;
  banner.className = "banner" + (kind ? " is-" + kind : "");
}

function appendLog(entry) {
  const row = document.createElement("div");
  row.className = "log__row";
  row.innerHTML = `<span class="log__time">${entry.time}</span><span class="log__text"></span>`;
  row.lastChild.textContent = entry.text;
  const log = $("log");
  log.appendChild(row);
  while (log.childElementCount > 200) log.removeChild(log.firstChild);
  log.scrollTop = log.scrollHeight;
}

renderAmount();
