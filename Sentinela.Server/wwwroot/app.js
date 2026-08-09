const deviceList = document.querySelector("#device-list");
const totalCount = document.querySelector("#total-count");
const onlineCount = document.querySelector("#online-count");
const offlineCount = document.querySelector("#offline-count");
const updateCount = document.querySelector("#update-count");
const lastUpdate = document.querySelector("#last-update");

function escapeHtml(value) {
  return String(value ?? "—")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
}

function formatBytes(bytes) {
  if (bytes === null || bytes === undefined) return "—";
  const units = ["B", "KB", "MB", "GB", "TB"];
  let value = Number(bytes);
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }
  return `${value.toLocaleString("pt-BR", { maximumFractionDigits: 1 })} ${units[unit]}`;
}

function compareVersions(left, right) {
  const parse = value => String(value ?? "0")
    .split(/[+-]/, 1)[0]
    .split(".")
    .map(part => Number.parseInt(part, 10) || 0);
  const leftParts = parse(left);
  const rightParts = parse(right);
  const length = Math.max(leftParts.length, rightParts.length);

  for (let index = 0; index < length; index++) {
    const difference = (leftParts[index] ?? 0) - (rightParts[index] ?? 0);
    if (difference !== 0) return Math.sign(difference);
  }

  return 0;
}

function isOutdated(device, latestVersion) {
  return Boolean(latestVersion) &&
    compareVersions(device.agentVersion, latestVersion) < 0;
}

function renderDevice(device, latestVersion) {
  const disks = device.disks?.length
    ? device.disks.map(disk => `${escapeHtml(disk.name)} ${formatBytes(disk.freeBytes)} livres`).join(" · ")
    : "Inventário pendente";

  const outdated = isOutdated(device, latestVersion);
  const versionState = outdated
    ? '<span class="version-badge outdated-badge">Atualização disponível</span>'
    : '<span class="version-badge">Atualizado</span>';

  return `
    <article class="device-card ${device.isOnline ? "" : "offline"} ${outdated ? "outdated" : ""}">
      <div class="status-line"></div>
      <div>
        <span class="label">COMPUTADOR</span>
        <div class="device-name">${escapeHtml(device.machineName)}</div>
        <div class="value">${escapeHtml(device.currentUser)}</div>
        <div class="agent-version">Agent ${escapeHtml(device.agentVersion)} ${versionState}</div>
      </div>
      <div>
        <span class="label">STATUS</span>
        <div class="status-text">${device.isOnline ? "Online" : "Offline"}</div>
        <div class="value">${new Date(device.lastReceivedAt).toLocaleString("pt-BR")}</div>
      </div>
      <div>
        <span class="label">REDE E MEMÓRIA</span>
        <div class="value">${escapeHtml(device.ipv4)}</div>
        <div class="value">${formatBytes(device.totalMemoryBytes)} RAM</div>
      </div>
      <div>
        <span class="label">WINDOWS E DISCOS</span>
        <div class="value">${escapeHtml(device.windowsVersion)}</div>
        <div class="value">${disks}</div>
      </div>
    </article>`;
}

async function refreshDevices() {
  try {
    const [devicesResponse, releaseResponse] = await Promise.all([
      fetch("/api/devices", { cache: "no-store" }),
      fetch("/api/agent-release", { cache: "no-store" })
    ]);
    if (!devicesResponse.ok || !releaseResponse.ok) {
      throw new Error("Falha ao consultar o servidor.");
    }

    const devices = await devicesResponse.json();
    const release = await releaseResponse.json();
    const online = devices.filter(device => device.isOnline).length;
    const outdated = devices.filter(device =>
      isOutdated(device, release.version)).length;

    totalCount.textContent = devices.length;
    onlineCount.textContent = online;
    offlineCount.textContent = devices.length - online;
    updateCount.textContent = outdated;
    deviceList.innerHTML = devices.length
      ? devices.map(device => renderDevice(device, release.version)).join("")
      : '<div class="empty">Nenhum Agent enviou informações ainda.</div>';
    lastUpdate.textContent = `Atualizado às ${new Date().toLocaleTimeString("pt-BR")}`;
  } catch (error) {
    deviceList.innerHTML = '<div class="empty">Não foi possível consultar o servidor.</div>';
    lastUpdate.textContent = "Servidor indisponível";
  }
}

refreshDevices();
setInterval(refreshDevices, 5000);
