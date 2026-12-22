
const container = document.getElementById("storage-list");
const breadcrumb = document.getElementById("breadcrumb");
const backButton = document.getElementById("backButton");

let currentFolderId = null;
let currentFolderName = "";
let currentRelativePath = "";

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

    breadcrumb.textContent = "";
    backButton.hidden = true;

    container.textContent = "Loading storage locations...";

    try {
        const folders = await apiRequest("/api/library/folders");

        container.innerHTML = "";

        if (folders.length === 0) {
            container.textContent = "No storage folders configured.";
            return;
        }

        folders.forEach((folder, index) => {
            const card = document.createElement("button");

            card.className = "storage-card";
            card.type = "button";

            const icon = document.createElement("span");
            icon.textContent = "📁";

            const name = document.createElement("strong");
            name.textContent = folder.name;

            const path = document.createElement("small");
            path.textContent = folder.path;

            card.append(icon, name, path);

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
    currentFolderId = folderId;
    currentRelativePath = relativePath;

    container.textContent = "Loading files...";

    backButton.hidden = false;

    updateBreadcrumb();

    try {
        const query = new URLSearchParams();

        if (relativePath) {
            query.set("path", relativePath);
        }

        const url =
            `/api/library/folders/${folderId}/items?${query}`;

        const items = await apiRequest(url);

        container.innerHTML = "";

        if (items.length === 0) {
            container.textContent = "This folder is empty.";
            return;
        }

        
items.forEach(item => {
    const card = document.createElement("div");
    card.className = "file-card";

    const icon = document.createElement("span");

    if (item.isDirectory) {
        icon.textContent = "📁";
    } else if (item.contentType.startsWith("image/")) {
        icon.textContent = "🖼️";
    } else if (item.contentType.startsWith("video/")) {
        icon.textContent = "🎬";
    } else if (item.contentType.startsWith("audio/")) {
        icon.textContent = "🎵";
    } else if (item.contentType === "application/pdf") {
        icon.textContent = "📕";
    } else {
        icon.textContent = "📄";
    }

    const details = document.createElement("div");
    details.className = "file-details";

    const name = document.createElement("strong");
    name.textContent = item.name;

    const info = document.createElement("small");

    info.textContent = item.isDirectory
        ? "Folder"
        : formatFileSize(item.size);

    details.append(name, info);

    card.append(icon, details);

    if (item.isDirectory) {
        card.classList.add("clickable");

        card.addEventListener("click", () => {
            loadFolder(folderId, item.relativePath);
        });
    } else {
        card.classList.add("file-card-item");

        const actions = document.createElement("div");
        actions.className = "file-actions";

        const openButton = document.createElement("button");
        openButton.textContent = item.canPreview
            ? "Open"
            : "Preview unavailable";

        openButton.addEventListener("click", () => {
    const isMedia =
        item.contentType.startsWith("image/") ||
        item.contentType.startsWith("video/");

    if (isMedia) {
        MediaViewer.open(items, item, folderId);
        return;
    }

    if (!item.canPreview) {
        const confirmed = window.confirm(
            `Preview is unavailable for "${item.name}".\n\n` +
            "Your browser may not support this file format.\n\n" +
            "Would you like to download the file instead?"
        );

        if (confirmed) {
            downloadFile(folderId, item.relativePath);
        }

        return;
    }

    const url = getFileUrl(folderId, item.relativePath);

    window.open(url, "_blank", "noopener");
});

        const downloadButton = document.createElement("button");
        downloadButton.textContent = "Download";

        downloadButton.addEventListener("click", () => {
            downloadFile(folderId, item.relativePath);
        });

        actions.append(openButton, downloadButton);

        card.appendChild(actions);
    }

    container.appendChild(card);
});


    } catch (error) {
        container.textContent = error.message;
    }
}

function updateBreadcrumb() {
    breadcrumb.innerHTML = "";

    const root = document.createElement("button");
    root.textContent = currentFolderName;

    root.addEventListener("click", () => {
        loadFolder(currentFolderId, "");
    });

    breadcrumb.appendChild(root);

    if (!currentRelativePath) return;

    const parts = currentRelativePath.split(/[\\/]/);
    let accumulatedPath = "";

    parts.forEach(part => {
        accumulatedPath = accumulatedPath
            ? accumulatedPath + "/" + part
            : part;

        const path = accumulatedPath;

        const separator = document.createElement("span");
        separator.textContent = " / ";

        const button = document.createElement("button");
        button.textContent = part;

        button.addEventListener("click", () => {
            loadFolder(currentFolderId, path);
        });

        breadcrumb.append(separator, button);
    });
}

function formatFileSize(bytes) {
    if (bytes === null || bytes === undefined) return "";

    if (bytes < 1024) return `${bytes} B`;

    const units = ["KB", "MB", "GB", "TB"];
    let size = bytes;
    let index = -1;

    do {
        size /= 1024;
        index++;
    } while (size >= 1024 && index < units.length - 1);

    return `${size.toFixed(2)} ${units[index]}`;
}

backButton.addEventListener("click", loadStorageFolders);

loadStorageFolders();

function getFileUrl(folderId, relativePath) {
    const query = new URLSearchParams({
        path: relativePath
    });

    return `/api/library/folders/${folderId}/file?${query}`;
}

function downloadFile(folderId, relativePath) {
    const query = new URLSearchParams({
        path: relativePath
    });

    const link = document.createElement("a");

    link.href =
        `/api/library/folders/${folderId}/download?${query}`;

    document.body.appendChild(link);
    link.click();
    link.remove();
}
