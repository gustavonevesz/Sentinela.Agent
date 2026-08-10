const deviceList = document.querySelector("#device-list");
const eventList = document.querySelector("#event-list");
const incidentPanel = document.querySelector("#incident-panel");
const incidentList = document.querySelector("#incident-list");
const incidentCount = document.querySelector("#incident-count");
const incidentToastStack = document.querySelector("#incident-toast-stack");
const totalCount = document.querySelector("#total-count");
const onlineCount = document.querySelector("#online-count");
const offlineCount = document.querySelector("#offline-count");
const updateCount = document.querySelector("#update-count");
const lastUpdate = document.querySelector("#last-update");
const filteredCount = document.querySelector("#filtered-count");
const searchFilter = document.querySelector("#search-filter");
const statusFilter = document.querySelector("#status-filter");
const departmentFilter = document.querySelector("#department-filter");
const floorFilter = document.querySelector("#floor-filter");
const clearFilters = document.querySelector("#clear-filters");
const metadataDialog = document.querySelector("#metadata-dialog");
const metadataForm = document.querySelector("#metadata-form");
const metadataMachine = document.querySelector("#metadata-machine");
const metadataAssetTag = document.querySelector("#metadata-asset-tag");
const metadataDisplayName = document.querySelector("#metadata-display-name");
const metadataDepartment = document.querySelector("#metadata-department");
const metadataFloor = document.querySelector("#metadata-floor");
const metadataError = document.querySelector("#metadata-error");

let devices = [];
let latestVersion = null;
let deviceEvents = [];
let activeIncidents = [];
let editingMachineName = null;

function escapeHtml(value) {
  return String(value ?? "—")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
}

function normalize(value) {
  return String(value ?? "")
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLocaleLowerCase("pt-BR")
    .trim();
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

function isOutdated(device) {
  return Boolean(latestVersion) &&
    compareVersions(device.agentVersion, latestVersion) < 0;
}

function locationText(device) {
  return [device.department, device.floor].filter(Boolean).join(" · ") || "Não informado";
}

function renderDevice(device) {
  const disks = device.disks?.length
    ? device.disks.map(disk => `${escapeHtml(disk.name)} ${formatBytes(disk.freeBytes)} livres`).join(" · ")
    : "Inventário pendente";
  const outdated = isOutdated(device);
  const versionState = outdated
    ? '<span class="version-badge outdated-badge">Atualização disponível</span>'
    : '<span class="version-badge">Atualizado</span>';
  const assetTag = device.assetTag
    ? escapeHtml(device.assetTag)
    : '<span class="missing-value">Patrimônio não informado</span>';
  const displayName = device.displayName || device.machineName;

  return `
    <article class="device-card ${device.isOnline ? "" : "offline"} ${outdated ? "outdated" : ""}">
      <div class="status-line"></div>
      <div>
        <span class="label">PATRIMÔNIO</span>
        <div class="asset-tag">${assetTag}</div>
        <div class="device-name">${escapeHtml(displayName)}</div>
        <div class="machine-name">${escapeHtml(device.machineName)}</div>
        <div class="agent-version">Agent ${escapeHtml(device.agentVersion)} ${versionState}</div>
      </div>
      <div>
        <span class="label">LOCALIZAÇÃO</span>
        <div class="value">${escapeHtml(locationText(device))}</div>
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
      <button class="edit-device" type="button" data-machine="${encodeURIComponent(device.machineName)}">Editar</button>
    </article>`;
}

function updateSelectOptions(select, values, emptyLabel) {
  const selected = select.value;
  const uniqueValues = [...new Set(values.filter(Boolean))]
    .sort((left, right) => left.localeCompare(right, "pt-BR"));

  select.innerHTML = `<option value="">${emptyLabel}</option>` +
    uniqueValues.map(value =>
      `<option value="${escapeHtml(value)}">${escapeHtml(value)}</option>`).join("");

  if (uniqueValues.includes(selected)) select.value = selected;
}

function filteredDevices() {
  const search = normalize(searchFilter.value);
  const status = statusFilter.value;
  const department = departmentFilter.value;
  const floor = floorFilter.value;

  return devices.filter(device => {
    const matchesSearch = !search || [
      device.assetTag,
      device.displayName,
      device.machineName,
      device.department,
      device.floor
    ].some(value => normalize(value).includes(search));
    const matchesStatus = status === "all" ||
      (status === "online" && device.isOnline) ||
      (status === "offline" && !device.isOnline);
    const matchesDepartment = !department || device.department === department;
    const matchesFloor = !floor || device.floor === floor;

    return matchesSearch && matchesStatus && matchesDepartment && matchesFloor;
  });
}

function renderFilteredDevices() {
  const visibleDevices = filteredDevices();
  filteredCount.textContent = `${visibleDevices.length} ${visibleDevices.length === 1 ? "computador exibido" : "computadores exibidos"}`;
  deviceList.innerHTML = visibleDevices.length
    ? visibleDevices.map(renderDevice).join("")
    : '<div class="empty">Nenhum computador corresponde aos filtros.</div>';
}

const eventLabels = {
  discovered: "Novo computador",
  offline: "Offline",
  online: "Online novamente",
  "metadata-updated": "Cadastro alterado"
};

function renderEvents() {
  eventList.innerHTML = deviceEvents.length
    ? deviceEvents.map(item => {
      const title = item.assetTag || item.displayName || item.machineName;
      const location = [item.department, item.floor].filter(Boolean).join(" · ");

      return `
        <article class="event-item event-${escapeHtml(item.eventType)}">
          <span class="event-marker"></span>
          <div class="event-main">
            <div class="event-title">
              <strong>${escapeHtml(eventLabels[item.eventType] ?? "Evento")}</strong>
              <span>${escapeHtml(title)}</span>
            </div>
            <p>${escapeHtml(item.description)}</p>
            <small>${escapeHtml(item.machineName)}${location ? ` · ${escapeHtml(location)}` : ""}</small>
          </div>
          <time datetime="${escapeHtml(item.occurredAt)}">
            ${new Date(item.occurredAt).toLocaleString("pt-BR")}
          </time>
        </article>`;
    }).join("")
    : '<div class="empty">Nenhum evento importante registrado.</div>';
}

function incidentIdentity(incident) {
  return incident.assetTag || incident.displayName || incident.machineName;
}

function renderIncidentCard(incident, compact = false) {
  const location = [incident.department, incident.floor].filter(Boolean).join(" · ");
  const identity = incidentIdentity(incident);

  return `
    <article class="incident-card ${compact ? "compact" : ""}">
      <span class="incident-pulse"></span>
      <div>
        <div class="incident-card-heading">
          <strong>Sem comunicação</strong>
          <span>AGUARDANDO RETORNO</span>
        </div>
        <div class="incident-identity">${escapeHtml(identity)}</div>
        <p>${escapeHtml(incident.machineName)}${location ? ` · ${escapeHtml(location)}` : ""}</p>
        <time datetime="${escapeHtml(incident.openedAt)}">
          Offline desde ${new Date(incident.openedAt).toLocaleString("pt-BR")}
        </time>
      </div>
    </article>`;
}

function renderIncidents() {
  incidentPanel.hidden = activeIncidents.length === 0;
  incidentCount.textContent = activeIncidents.length;
  incidentList.innerHTML = activeIncidents.map(item => renderIncidentCard(item)).join("");

  const visibleToasts = activeIncidents.slice(0, 3);
  const remaining = activeIncidents.length - visibleToasts.length;
  incidentToastStack.innerHTML = visibleToasts
    .map(item => renderIncidentCard(item, true))
    .join("") + (remaining > 0
      ? `<div class="remaining-incidents">+${remaining} outros incidentes no painel</div>`
      : "");
}

function openMetadataDialog(machineName) {
  const device = devices.find(item => item.machineName === machineName);
  if (!device) return;

  editingMachineName = machineName;
  metadataMachine.textContent = machineName;
  metadataAssetTag.value = device.assetTag ?? "";
  metadataDisplayName.value = device.displayName ?? "";
  metadataDepartment.value = device.department ?? "";
  metadataFloor.value = device.floor ?? "";
  metadataError.textContent = "";
  metadataDialog.showModal();
  metadataAssetTag.focus();
}

async function saveMetadata(event) {
  event.preventDefault();
  if (!editingMachineName) return;

  metadataError.textContent = "";
  try {
    const response = await fetch(
      `/api/devices/${encodeURIComponent(editingMachineName)}/metadata`,
      {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          assetTag: metadataAssetTag.value,
          displayName: metadataDisplayName.value,
          department: metadataDepartment.value,
          floor: metadataFloor.value
        })
      });
    const result = await response.json().catch(() => ({}));

    if (!response.ok) {
      metadataError.textContent = result.error ?? "Não foi possível salvar o cadastro.";
      return;
    }

    metadataDialog.close();
    editingMachineName = null;
    await refreshDevices();
  } catch {
    metadataError.textContent = "O servidor ficou indisponível. Tente novamente.";
  }
}

async function refreshDevices() {
  try {
    const [devicesResponse, releaseResponse, eventsResponse, incidentsResponse] = await Promise.all([
      fetch("/api/devices", { cache: "no-store" }),
      fetch("/api/agent-release", { cache: "no-store" }),
      fetch("/api/events?limit=25", { cache: "no-store" }),
      fetch("/api/incidents?limit=500", { cache: "no-store" })
    ]);
    if (!devicesResponse.ok || !releaseResponse.ok ||
        !eventsResponse.ok || !incidentsResponse.ok) {
      throw new Error("Falha ao consultar o servidor.");
    }

    devices = await devicesResponse.json();
    const release = await releaseResponse.json();
    deviceEvents = await eventsResponse.json();
    activeIncidents = await incidentsResponse.json();
    latestVersion = release.version;
    const online = devices.filter(device => device.isOnline).length;
    const outdated = devices.filter(isOutdated).length;
    const knownMachines = new Set([
      ...devices.map(device => normalize(device.machineName)),
      ...activeIncidents.map(incident => normalize(incident.machineName))
    ]);

    totalCount.textContent = knownMachines.size;
    onlineCount.textContent = online;
    offlineCount.textContent = activeIncidents.length;
    updateCount.textContent = outdated;
    updateSelectOptions(
      departmentFilter,
      devices.map(device => device.department),
      "Todos os setores");
    updateSelectOptions(
      floorFilter,
      devices.map(device => device.floor),
      "Todos os andares");
    renderFilteredDevices();
    renderEvents();
    renderIncidents();
    lastUpdate.textContent = `Atualizado às ${new Date().toLocaleTimeString("pt-BR")}`;
  } catch (error) {
    deviceList.innerHTML = '<div class="empty">Não foi possível consultar o servidor.</div>';
    eventList.innerHTML = '<div class="empty">Não foi possível consultar o histórico.</div>';
    incidentToastStack.innerHTML = "";
    lastUpdate.textContent = "Servidor indisponível";
  }
}

[searchFilter, statusFilter, departmentFilter, floorFilter]
  .forEach(control => control.addEventListener("input", renderFilteredDevices));

clearFilters.addEventListener("click", () => {
  searchFilter.value = "";
  statusFilter.value = "all";
  departmentFilter.value = "";
  floorFilter.value = "";
  renderFilteredDevices();
});

deviceList.addEventListener("click", event => {
  const button = event.target.closest(".edit-device");
  if (button) openMetadataDialog(decodeURIComponent(button.dataset.machine));
});

metadataForm.addEventListener("submit", saveMetadata);
document.querySelector("#close-dialog").addEventListener("click", () => metadataDialog.close());
document.querySelector("#cancel-metadata").addEventListener("click", () => metadataDialog.close());

refreshDevices();
setInterval(refreshDevices, 2000);
