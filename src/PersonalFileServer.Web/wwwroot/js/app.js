const container = document.getElementById("storage-list");
const breadcrumb = document.getElementById("breadcrumb");
const backButton = document.getElementById("backButton");
const toolbar = document.getElementById("libraryToolbar");
const searchInput = document.getElementById("searchInput");
const sortSelect = document.getElementById("sortSelect");
const folderSummary = document.getElementById("folderSummary");
const libraryTitle = document.getElementById("libraryTitle");
const gridViewButton = document.getElementById("gridViewButton");
const listViewButton = document.getElementById("listViewButton");

let currentFolderId = null;
let currentFolderName = "";
let currentRelativePath = "";
let currentItems = [];
let currentView = "grid";
let searchRequestVersion = 0;

async function apiRequest(url) {
    const response = await fetch(url);
    if (!response.ok) {
        const message = await response.text();
        throw new Error(message || "Request failed.");
    }
    return response.json();
}

async function loadStorageFolders() {
    currentFolderId = null;
    currentRelativePath = "";
    currentItems = [];
    breadcrumb.textContent = "";
    backButton.hidden = true;
    toolbar.hidden = true;
    folderSummary.textContent = "";
    libraryTitle.textContent = "File Library";
    container.className = "storage-list";
    container.textContent = "Loading storage locations...";

    try {
        const folders = await apiRequest("/api/library/folders");
        container.replaceChildren();
        if (!folders.length) {
            container.textContent = "No storage folders configured.";
            return;
        }

        folders.forEach((folder, index) => {
            const card = document.createElement("button");
            card.className = "storage-card";
            card.type = "button";

            const icon = document.createElement("span");
            icon.className = "storage-icon";
            icon.textContent = "📁";

            const details = document.createElement("span");
            details.className = "storage-details";
            const name = document.createElement("strong");
            name.textContent = folder.name;
            const path = document.createElement("small");
            path.textContent = folder.path;
            details.append(name, path);
            card.append(icon, details);
            card.addEventListener("click", () => {
                currentFolderName = folder.name;
                loadFolder(index, "");
            });
            container.appendChild(card);
        });
    } catch (error) {
        container.textContent = error.message;
    }
}

async function loadFolder(folderId, relativePath) {
    searchRequestVersion++;
    currentFolderId = folderId;
    currentRelativePath = relativePath;
    currentItems = [];
    container.textContent = "Loading files...";
    container.className = currentView === "grid" ? "file-grid" : "file-list";
    backButton.hidden = false;
    toolbar.hidden = false;
    searchInput.value = "";
    updateBreadcrumb();

    try {
        const query = new URLSearchParams();
        if (relativePath) query.set("path", relativePath);
        const items = await apiRequest(`/api/library/folders/${folderId}/items?${query}`);
        currentItems = items;
        renderItems();
    } catch (error) {
        container.textContent = error.message;
        folderSummary.textContent = "";
    }
}

function renderItems() {
    const sorted = [...currentItems].sort(compareItems);

    const folderCount = currentItems.filter(item => item.isDirectory).length;
    const fileItems = currentItems.filter(item => !item.isDirectory);
    const totalBytes = fileItems.reduce((sum, item) => sum + (item.size || 0), 0);
    folderSummary.textContent = `${folderCount} folder${folderCount === 1 ? "" : "s"} · ${fileItems.length} file${fileItems.length === 1 ? "" : "s"} · ${formatFileSize(totalBytes)} in this folder`;

    container.replaceChildren();
    container.className = currentView === "grid" ? "file-grid" : "file-list";

    if (!sorted.length) {
        container.textContent = searchInput.value.trim()
            ? "No matching files or folders in this storage location."
            : "This folder is empty.";
        return;
    }

    sorted.forEach(item => container.appendChild(createItemCard(item)));
}

function compareItems(a, b) {
    // Directories remain grouped before files for every sort order.
    if (a.isDirectory !== b.isDirectory) return a.isDirectory ? -1 : 1;
    const [field, direction] = sortSelect.value.split("-");
    let result = 0;
    if (field === "date") result = new Date(a.lastModified) - new Date(b.lastModified);
    else if (field === "size") result = (a.size || 0) - (b.size || 0);
    else if (field === "type") result = getExtension(a.name).localeCompare(getExtension(b.name)) || a.name.localeCompare(b.name);
    else result = a.name.localeCompare(b.name, undefined, { numeric: true, sensitivity: "base" });
    return direction === "desc" ? -result : result;
}

function createItemCard(item) {
    const card = document.createElement("article");
    card.className = item.isDirectory ? "file-card folder-card" : "file-card";
    if (currentView === "list") card.classList.add("list-item");

    const preview = document.createElement("div");
    preview.className = "file-preview";

    if (item.isDirectory) {
        preview.classList.add("folder-preview");
        preview.textContent = "📁";
    } else if (item.contentType.startsWith("image/")) {
        const image = document.createElement("img");
        image.loading = "lazy";
        image.alt = item.name;
        image.src = getFileUrl(currentFolderId, item.relativePath);
        image.addEventListener("error", () => {
            preview.replaceChildren();
            preview.textContent = "🖼️";
            preview.classList.add("preview-fallback");
        }, { once: true });
        preview.appendChild(image);
    } else {
        preview.classList.add("file-type-preview");
        preview.textContent = getFileIcon(item);
        if (item.contentType.startsWith("video/")) {
            const play = document.createElement("span");
            play.className = "video-play-mark";
            play.textContent = "▶";
            preview.appendChild(play);
        }
    }

    const details = document.createElement("div");
    details.className = "file-details";
    const name = document.createElement("strong");
    name.textContent = item.name;
    name.title = item.name;
    const info = document.createElement("small");
    info.textContent = item.isDirectory ? "Folder" : `${formatFileSize(item.size)} · ${formatDate(item.lastModified)}`;
    details.append(name, info);

    card.append(preview, details);

    if (item.isDirectory) {
        card.classList.add("clickable");
        card.addEventListener("click", () => loadFolder(currentFolderId, item.relativePath));
    } else {
        const actions = document.createElement("div");
        actions.className = "file-actions";
        const openButton = document.createElement("button");
        openButton.type = "button";
        openButton.textContent = item.canPreview ? "Open" : "Download to open";
        openButton.addEventListener("click", () => openFile(item));
        const downloadButton = document.createElement("button");
        downloadButton.type = "button";
        downloadButton.textContent = "Download";
        downloadButton.addEventListener("click", () => downloadFile(currentFolderId, item.relativePath));
        actions.append(openButton, downloadButton);
        card.appendChild(actions);

        if (item.contentType.startsWith("image/") || item.contentType.startsWith("video/")) {
            preview.classList.add("media-clickable");
            preview.addEventListener("click", () => openMedia(item));
        }
    }
    return card;
}

function openFile(item) {
    const isMedia = item.contentType.startsWith("image/") || item.contentType.startsWith("video/");
    if (isMedia) {
        openMedia(item);
        return;
    }
    if (!item.canPreview) {
        if (window.confirm(`Preview is unavailable for "${item.name}".\n\nWould you like to download it?`)) {
            downloadFile(currentFolderId, item.relativePath);
        }
        return;
    }
    window.open(getFileUrl(currentFolderId, item.relativePath), "_blank", "noopener");
}

function openMedia(item) {
    if (window.MediaViewer) MediaViewer.open(currentItems, item, currentFolderId);
}

function getFileIcon(item) {
    if (item.contentType.startsWith("video/")) return "🎬";
    if (item.contentType.startsWith("audio/")) return "🎵";
    if (item.contentType === "application/pdf") return "📕";
    const ext = getExtension(item.name);
    if ([".zip", ".rar", ".7z", ".tar", ".gz"].includes(ext)) return "🗜️";
    if ([".doc", ".docx", ".rtf"].includes(ext)) return "📝";
    if ([".xls", ".xlsx", ".csv"].includes(ext)) return "📊";
    if ([".ppt", ".pptx"].includes(ext)) return "📽️";
    return "📄";
}

function getExtension(name) {
    const index = name.lastIndexOf(".");
    return index >= 0 ? name.slice(index).toLowerCase() : "";
}

function updateBreadcrumb() {
    breadcrumb.replaceChildren();
    const root = document.createElement("button");
    root.textContent = currentFolderName;
    root.addEventListener("click", () => loadFolder(currentFolderId, ""));
    breadcrumb.appendChild(root);
    if (!currentRelativePath) return;

    const parts = currentRelativePath.split(/[\\/]/);
    let accumulatedPath = "";
    parts.forEach(part => {
        accumulatedPath = accumulatedPath ? `${accumulatedPath}/${part}` : part;
        const separator = document.createElement("span");
        separator.textContent = " / ";
        const button = document.createElement("button");
        button.textContent = part;
        const path = accumulatedPath;
        button.addEventListener("click", () => loadFolder(currentFolderId, path));
        breadcrumb.append(separator, button);
    });
}

function formatFileSize(bytes) {
    if (bytes === null || bytes === undefined) return "";
    if (bytes < 1024) return `${bytes} B`;
    const units = ["KB", "MB", "GB", "TB"];
    let size = bytes;
    let index = -1;
    do { size /= 1024; index++; } while (size >= 1024 && index < units.length - 1);
    return `${size.toFixed(2)} ${units[index]}`;
}

function formatDate(value) {
    if (!value) return "Date unavailable";
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? "Date unavailable" : date.toLocaleDateString();
}

function getFileUrl(folderId, relativePath) {
    const query = new URLSearchParams({ path: relativePath });
    return `/api/library/folders/${folderId}/file?${query}`;
}

function downloadFile(folderId, relativePath) {
    const query = new URLSearchParams({ path: relativePath });
    const link = document.createElement("a");
    link.href = `/api/library/folders/${folderId}/download?${query}`;
    document.body.appendChild(link);
    link.click();
    link.remove();
}

backButton.addEventListener("click", loadStorageFolders);
searchInput.addEventListener("input", handleSearchInput);
sortSelect.addEventListener("change", renderItems);
gridViewButton.addEventListener("click", () => setView("grid"));
listViewButton.addEventListener("click", () => setView("list"));


async function handleSearchInput() {
    const term = searchInput.value.trim();
    const requestVersion = ++searchRequestVersion;

    if (!term) {
        try {
            const query = new URLSearchParams();
            if (currentRelativePath) query.set("path", currentRelativePath);
            currentItems = await apiRequest(
                `/api/library/folders/${currentFolderId}/items?${query}`);
            if (requestVersion === searchRequestVersion) renderItems();
        } catch (error) {
            container.textContent = error.message;
        }
        return;
    }

    container.textContent = "Searching this storage location...";
    try {
        const query = new URLSearchParams({ query: term });
        const results = await apiRequest(
            `/api/library/folders/${currentFolderId}/search?${query}`);
        if (requestVersion !== searchRequestVersion) return;
        currentItems = results;
        renderItems();
    } catch (error) {
        if (requestVersion === searchRequestVersion) container.textContent = error.message;
    }
}

function setView(view) {
    currentView = view;
    gridViewButton.classList.toggle("active", view === "grid");
    listViewButton.classList.toggle("active", view === "list");
    if (currentFolderId !== null) renderItems();
}

loadStorageFolders();
