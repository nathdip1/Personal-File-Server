
window.MediaViewer = (() => {
    let mediaFiles = [];
    let currentIndex = 0;
    let folderId = null;
    let touchStartX = 0;
    let touchStartY = 0;

    const overlay = document.createElement("div");
    overlay.id = "mediaViewer";
    overlay.className = "media-viewer";
    overlay.setAttribute("aria-hidden", "true");

    overlay.innerHTML = `
        <div class="media-viewer-header">
            <div class="media-viewer-file-info">
                <strong id="mediaViewerName"></strong>
                <span id="mediaViewerCounter"></span>
            </div>

            <button type="button"
                    id="mediaViewerClose"
                    class="media-viewer-close"
                    aria-label="Close viewer">
                ✕
            </button>
        </div>

        <button type="button"
                id="mediaViewerPrevious"
                class="media-viewer-arrow previous"
                aria-label="Previous file">
            &#10094;
        </button>

        <div id="mediaViewerContent" class="media-viewer-content"></div>

        <button type="button"
                id="mediaViewerNext"
                class="media-viewer-arrow next"
                aria-label="Next file">
            &#10095;
        </button>

        <div class="media-viewer-footer">
            <span>← Previous</span>
            <span>Swipe or use arrow keys</span>
            <span>Next →</span>
        </div>
    `;

    document.body.appendChild(overlay);

    const content = overlay.querySelector("#mediaViewerContent");
    const fileName = overlay.querySelector("#mediaViewerName");
    const counter = overlay.querySelector("#mediaViewerCounter");
    const previousButton = overlay.querySelector("#mediaViewerPrevious");
    const nextButton = overlay.querySelector("#mediaViewerNext");
    const closeButton = overlay.querySelector("#mediaViewerClose");

    function getFileUrl(file) {
        const query = new URLSearchParams({
            path: file.relativePath
        });

        return `/api/library/folders/${folderId}/file?${query}`;
    }

    function render() {
        if (!mediaFiles.length) return;

        const file = mediaFiles[currentIndex];

        fileName.textContent = file.name;
        counter.textContent =
            `${currentIndex + 1} / ${mediaFiles.length}`;

        previousButton.disabled = currentIndex === 0;
        nextButton.disabled = currentIndex === mediaFiles.length - 1;

        content.innerHTML = "";

        const url = getFileUrl(file);

        if (file.contentType.startsWith("image/")) {
            const image = document.createElement("img");

            image.className = "media-viewer-image";
            image.src = url;
            image.alt = file.name;

            content.appendChild(image);
        }
        else if (file.contentType.startsWith("video/")) {
            const video = document.createElement("video");

            video.className = "media-viewer-video";
            video.src = url;
            video.controls = true;
            video.autoplay = true;
            video.playsInline = true;
            video.preload = "metadata";

            content.appendChild(video);
        }

        preloadNextImage();
    }

    function preloadNextImage() {
        const nextFile = mediaFiles[currentIndex + 1];

        if (!nextFile ||
            !nextFile.contentType.startsWith("image/")) {
            return;
        }

        const image = new Image();
        image.src = getFileUrl(nextFile);
    }

    function next() {
        if (currentIndex >= mediaFiles.length - 1) return;

        currentIndex++;
        render();
    }

    function previous() {
        if (currentIndex <= 0) return;

        currentIndex--;
        render();
    }

    function open(files, selectedFile, selectedFolderId) {
        mediaFiles = files.filter(file =>
            !file.isDirectory &&
            (
                file.contentType.startsWith("image/") ||
                file.contentType.startsWith("video/")
            )
        );

        folderId = selectedFolderId;

        currentIndex = mediaFiles.findIndex(file =>
            file.relativePath === selectedFile.relativePath
        );

        if (currentIndex < 0) return;

        overlay.classList.add("active");
        overlay.setAttribute("aria-hidden", "false");

        document.body.classList.add("media-viewer-open");

        render();
    }

    function close() {
        overlay.classList.remove("active");
        overlay.setAttribute("aria-hidden", "true");

        document.body.classList.remove("media-viewer-open");

        content.innerHTML = "";

        mediaFiles = [];
        currentIndex = 0;
    }

    function handleKeyboard(event) {
        if (!overlay.classList.contains("active")) return;

        if (event.key === "ArrowRight") {
            event.preventDefault();
            next();
        }
        else if (event.key === "ArrowLeft") {
            event.preventDefault();
            previous();
        }
        else if (event.key === "Escape") {
            event.preventDefault();
            close();
        }
    }

    function handleTouchStart(event) {
        touchStartX = event.changedTouches[0].screenX;
        touchStartY = event.changedTouches[0].screenY;
    }

    function handleTouchEnd(event) {
        const deltaX =
            event.changedTouches[0].screenX - touchStartX;

        const deltaY =
            event.changedTouches[0].screenY - touchStartY;

        if (Math.abs(deltaX) < 60 ||
            Math.abs(deltaX) < Math.abs(deltaY)) {
            return;
        }

        if (deltaX < 0) {
            next();
        } else {
            previous();
        }
    }

    previousButton.addEventListener("click", previous);
    nextButton.addEventListener("click", next);
    closeButton.addEventListener("click", close);

    overlay.addEventListener("click", event => {
        if (event.target === overlay) close();
    });

    content.addEventListener("touchstart", handleTouchStart, {
        passive: true
    });

    content.addEventListener("touchend", handleTouchEnd, {
        passive: true
    });

    document.addEventListener("keydown", handleKeyboard);

    return {
        open,
        close
    };
})();
