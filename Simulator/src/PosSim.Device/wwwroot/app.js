// Cihaz simülatörü arayüzü. Sunucudan SSE ile durum ve protokol günlüğü gelir;
// kupür tuşları / ayarlar POST ile geri gönderilir.

const NOTES = [5000, 2000, 1000, 500];
const COINS = [200, 100, 50, 20, 10, 5, 2, 1];
const ACTIVE_STATES = ["WaitingPayment", "NoteRejected", "Counting", "Dispensing", "Refunding"];

const devices = {};      // device -> son durum
const logs = {};         // device -> satırlar
let selected = null;
let lastState = {};      // device -> önceki durum (geçiş yakalamak için)
let lastInserted = {};   // device -> önceki atılan tutar

const $ = (id) => document.getElementById(id);
const money = (cents) => (cents / 100).toLocaleString("tr-TR", { minimumFractionDigits: 2 }) + " €";

// --------------------------------------------------------------- olay akışı

const feed = new EventSource("/events");
feed.onopen = () => $("feedDot").classList.add("is-live");
feed.onerror = () => $("feedDot").classList.remove("is-live");
feed.onmessage = (event) => {
  const message = JSON.parse(event.data);
  if (message.type === "state") onState(message);
  else if (message.type === "log") onLog(message);
};

function onState(state) {
  const previous = lastState[state.device];
  const previousInserted = lastInserted[state.device] || 0;
  devices[state.device] = state;

  if (!selected) selectDevice(state.device);
  buildTabs();

  // Yeni ödeme başladıysa o cihaza otomatik geç (cihaz önceki işlemden
  // "tamamlandı"da kalmış olabilir, o yüzden Idle şartı aranmaz).
  if (state.state === "WaitingPayment" && previous !== "WaitingPayment") selectDevice(state.device);

  if (state.device === selected) {
    render(state);
    // Para atıldıysa uçuş animasyonu.
    if (state.inserted > previousInserted) flyMoney(state.inserted - previousInserted, false);
    if (state.state === "NoteRejected" && previous !== "NoteRejected") flyMoney(0, true);
  }

  lastState[state.device] = state.state;
  lastInserted[state.device] = state.inserted;
}

function onLog(entry) {
  (logs[entry.device] ||= []).push(entry);
  if (logs[entry.device].length > 300) logs[entry.device].shift();
  if (entry.device === selected) appendLog(entry);
}

// ------------------------------------------------------------------ tablar

function buildTabs() {
  const tabs = $("tabs");
  const order = ["CashDro", "Glory", "Cashmatic", "Cashlogy"];
  order.forEach((name) => {
    const state = devices[name];
    if (!state) return;
    let tab = document.querySelector(`.tab[data-device="${name}"]`);
    if (!tab) {
      tab = document.createElement("button");
      tab.className = "tab";
      tab.dataset.device = name;
      tab.innerHTML = `<span class="tab__dot"></span>${state.name}`;
      tab.onclick = () => selectDevice(name);
      tabs.appendChild(tab);
    }
    tab.style.setProperty("--tabcolor", state.accent);
    tab.classList.toggle("is-on", name === selected);
    tab.classList.toggle("is-busy", ACTIVE_STATES.includes(state.state));
  });
}

function selectDevice(name) {
  selected = name;
  buildTabs();
  const state = devices[name];
  if (state) {
    render(state);
    $("log").innerHTML = "";
    (logs[name] || []).forEach(appendLog);
  }
}

// ------------------------------------------------------------- cihaz ekranı

function render(state) {
  document.documentElement.style.setProperty("--accent", state.accent);

  $("brand").textContent = state.name.toUpperCase();
  $("model").textContent = state.vendor;
  $("screenLabel").textContent = state.screenLabel;
  $("transportLabel").textContent = state.transport + " · " + state.statusStyle;

  const screen = $("screen");
  screen.classList.toggle("is-success", state.tone === "success");
  screen.classList.toggle("is-error", state.tone === "error");

  $("amount").textContent = state.requested > 0 ? money(state.requested) : "";
  $("line1").textContent = state.busy ? state.line1 + dots() : state.line1;
  $("line2").textContent = state.line2;

  const bar = $("progressBar");
  bar.classList.toggle("is-busy", state.busy);
  if (!state.busy) {
    const ratio = state.requested > 0 ? Math.min(1, state.inserted / state.requested) : 0;
    bar.style.width = (ratio * 100).toFixed(0) + "%";
  }

  $("led").classList.toggle("is-on", state.posConnected);
  $("posState").textContent = state.posConnected ? "POS bağlı" : "POS bağlı değil";
  $("posState").className = "pill " + (state.posConnected ? "pill--on" : "pill--off");

  const waiting = state.state === "WaitingPayment";
  $("slotNote").classList.toggle("is-hot", waiting);
  $("slotCoin").classList.toggle("is-hot", waiting);

  $("tRequested").textContent = money(state.requested);
  $("tInserted").textContent = money(state.inserted);
  $("tChange").textContent = money(state.dispensed);
  $("tShort").textContent = money(state.notDispensed);

  renderTray(state);
  renderDenoms(waiting);
  renderInventory(state);
  renderSettings(state);
}

let dotTick = 0;
setInterval(() => {
  dotTick++;
  const state = devices[selected];
  if (state && state.busy) $("line1").textContent = state.line1 + dots();
  $("clock").textContent = new Date().toLocaleTimeString("tr-TR");
}, 400);
const dots = () => ".".repeat((dotTick % 3) + 1);

function renderTray(state) {
  const tray = $("trayItems");
  const signature = JSON.stringify(state.changeItems) + state.state;
  if (tray.dataset.signature === signature) return;
  tray.dataset.signature = signature;
  tray.innerHTML = "";
  state.changeItems.forEach((item, index) => {
    for (let i = 0; i < item.count; i++) {
      const chip = document.createElement("span");
      chip.className = item.value >= 500 ? "note" : "coin";
      chip.textContent = money(item.value);
      chip.style.animationDelay = (index * 60 + i * 45) + "ms";
      tray.appendChild(chip);
    }
  });
}

function renderDenoms(enabled) {
  if (!$("notes").hasChildNodes()) {
    NOTES.forEach((value) => $("notes").appendChild(denomButton(value, false)));
    COINS.forEach((value) => $("coins").appendChild(denomButton(value, true)));
  }
  document.querySelectorAll(".denom").forEach((button) => (button.disabled = !enabled));
  $("insertHint").textContent = enabled
    ? "Kupüre bas: müşteri o parayı makineye atar."
    : "Ödeme başlayınca kupürler etkinleşir.";
}

function denomButton(value, isCoin) {
  const button = document.createElement("button");
  button.className = "denom" + (isCoin ? " denom--coin" : "");
  button.textContent = value >= 100 ? value / 100 + " €" : value + " ct";
  button.disabled = true;
  button.onclick = () => post(`/ui/${selected}/insert?value=${value}`);
  return button;
}

function renderInventory(state) {
  const rows = state.inventory.map((item) => {
    const full = item.value >= 500 ? 15 : 40;
    const ratio = Math.min(100, (item.pieces / full) * 100);
    return `<tr>
      <td>${money(item.value)}</td>
      <td><div class="bar ${item.pieces === 0 ? "is-empty" : ""}"><i style="width:${ratio}%"></i></div></td>
      <td>${item.pieces}</td>
    </tr>`;
  });
  $("inventory").innerHTML = rows.join("");
}

function renderSettings(state) {
  document.querySelectorAll(".mode").forEach((button) =>
    button.classList.toggle("is-on", button.dataset.mode === state.mode));
  $("tempo").value = state.stepMs;
  $("tempoLabel").textContent = state.stepMs + " ms" + (state.stepMs === 600 ? " (gerçek)" : "");
  document.querySelectorAll("[data-fault]").forEach((box) => {
    box.checked = !!state.faults[box.dataset.fault];
  });
  // Oturum düşmesi yalnızca Glory ve Cashmatic protokollerinde anlamlı.
  const supported = state.device === "Glory" || state.device === "Cashmatic";
  const box = document.querySelector('[data-fault="sessionDrop"]');
  box.disabled = !supported;
  $("sessionDropNote").textContent = supported ? "" : "(bu protokolde yok)";
}

function flyMoney(amount, rejected) {
  const flyer = document.createElement("span");
  flyer.className = "fly" + (rejected ? " fly--reject" : "");
  flyer.textContent = rejected ? "RED" : money(amount);
  $("flyer").appendChild(flyer);
  setTimeout(() => flyer.remove(), 1000);
}

function appendLog(entry) {
  const row = document.createElement("div");
  row.className = "log__row";
  const style = entry.dir === "POS→CİHAZ" ? "in" : entry.dir === "CİHAZ→POS" ? "out" : "sys";
  row.innerHTML = `<span class="log__time">${entry.time}</span>`
    + `<span class="log__dir log__dir--${style}">${entry.dir}</span>`
    + `<span class="log__text"></span>`;
  row.lastChild.textContent = entry.text;
  const log = $("log");
  log.appendChild(row);
  while (log.childElementCount > 300) log.removeChild(log.firstChild);
  log.scrollTop = log.scrollHeight;
}

// ------------------------------------------------------------------ komutlar

const post = (url, body) =>
  fetch(url, {
    method: "POST",
    headers: body ? { "Content-Type": "application/json" } : {},
    body: body ? JSON.stringify(body) : undefined,
  });

const settings = (patch) => post(`/ui/${selected}/settings`, patch);

document.querySelectorAll(".mode").forEach((button) => {
  button.onclick = () => settings({ mode: button.dataset.mode });
});
$("tempo").oninput = (event) => {
  $("tempoLabel").textContent = event.target.value + " ms"
    + (+event.target.value === 600 ? " (gerçek)" : "");
};
$("tempo").onchange = (event) => settings({ stepMs: +event.target.value });
document.querySelectorAll("[data-fault]").forEach((box) => {
  box.onchange = () => settings({ [box.dataset.fault]: box.checked });
});

$("btnCancel").onclick = () => post(`/ui/${selected}/cancel`);
$("btnJam").onclick = () => post(`/ui/${selected}/jam`);
$("btnRefill").onclick = () => post(`/ui/${selected}/refill`);
$("btnReset").onclick = () => post(`/ui/${selected}/reset`);
