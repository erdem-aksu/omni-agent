(function () {
    let loadedScripts = [];

    let loadScript = (scriptPath) => {
        if (loadedScripts[scriptPath]) {
            return new this.Promise(function (resolve) {
                resolve();
            });
        }

        return new Promise(function (resolve, reject) {
            let script = document.createElement("script");
            script.src = scriptPath;
            script.type = "text/javascript";

            loadedScripts[scriptPath] = true;

            script.onload = function () {
                resolve(scriptPath);
            };

            script.onerror = function () {
                console.log(scriptPath + " load failed");
                reject(scriptPath);
            }

            document["body"].appendChild(script);
        });
    };

    let loadScripts = (scriptPaths) => {
        let promises = [];

        scriptPaths.forEach(function (scriptPath) {
            promises.push(window.OmniAgent.loadScript(scriptPath));
        });

        return this.Promise.all(promises);
    };

    let scrollToBottom = (selector, force) => {
        const scroll = () => {
            const element = document.querySelector(selector);
            if (!element) {
                return;
            }

            if (!element.__oaScrollTracked) {
                element.__oaScrollTracked = true;
                element.addEventListener('scroll', () => {
                    element.__oaStickToBottom = element.scrollHeight - element.scrollTop - element.clientHeight < 150;
                }, { passive: true });
            }

            if (force || element.__oaStickToBottom !== false) {
                element.scrollTop = element.scrollHeight;
                element.__oaStickToBottom = true;
            }
        };

        requestAnimationFrame(() => requestAnimationFrame(scroll));
    };

    window.OmniAgent = {
        loadScript: loadScript,
        loadScripts: loadScripts,
        scrollToBottom: scrollToBottom
    };
})();

if (!window.__oaTabWheelHandler) {
    window.__oaTabWheelHandler = true;

    const getTabContent = (target) => target.closest ? target.closest('.oa-editor-tabs .mud-tabs-tabbar-content') : null;

    document.addEventListener('wheel', function (event) {
        const content = getTabContent(event.target);
        if (!content || content.scrollWidth <= content.clientWidth || Math.abs(event.deltaY) <= Math.abs(event.deltaX)) {
            return;
        }

        event.preventDefault();
        content.scrollLeft += event.deltaY * (event.deltaMode === 1 ? 33 : 1);
    }, { passive: false });

    let dragContent = null;
    let dragStartX = 0;
    let dragStartScroll = 0;
    let dragMoved = false;
    let suppressClick = false;

    const endDrag = () => {
        if (dragContent && dragMoved) {
            dragContent.classList.remove('oa-dragging');
            suppressClick = true;
        }

        dragContent = null;
        dragMoved = false;
    };

    document.addEventListener('pointerdown', function (event) {
        if (event.button !== 0 || (event.pointerType !== 'mouse' && event.pointerType !== 'pen')) {
            return;
        }

        const content = getTabContent(event.target);
        if (!content || content.scrollWidth <= content.clientWidth) {
            return;
        }

        dragContent = content;
        dragStartX = event.clientX;
        dragStartScroll = content.scrollLeft;
        dragMoved = false;
    });

    document.addEventListener('pointermove', function (event) {
        if (!dragContent) {
            return;
        }

        const dx = event.clientX - dragStartX;
        if (!dragMoved && Math.abs(dx) > 4) {
            dragMoved = true;
            dragContent.classList.add('oa-dragging');
        }

        if (dragMoved) {
            dragContent.scrollLeft = dragStartScroll - dx;
        }
    });

    document.addEventListener('pointerup', endDrag);
    document.addEventListener('pointercancel', function () {
        suppressClick = false;
        endDrag();
        suppressClick = false;
    });

    document.addEventListener('click', function (event) {
        if (!suppressClick) {
            return;
        }

        suppressClick = false;
        event.preventDefault();
        event.stopPropagation();
    }, true);

    document.addEventListener('click', function (event) {
        const tab = event.target.closest ? event.target.closest('.oa-editor-tabs .mud-tab') : null;
        if (!tab) {
            return;
        }

        const content = tab.closest('.mud-tabs-tabbar-content');
        if (!content || content.scrollWidth <= content.clientWidth) {
            return;
        }

        const revealTab = (el) => {
            const contentRect = content.getBoundingClientRect();
            const tabRect = el.getBoundingClientRect();
            if (tabRect.right > contentRect.right) {
                content.scrollLeft += tabRect.right - contentRect.right + 12;
            } else if (tabRect.left < contentRect.left) {
                content.scrollLeft -= contentRect.left - tabRect.left + 12;
            }
        };

        revealTab(tab);

        const started = Date.now();
        let lastSignature = '';
        let stableCount = 0;
        const tick = () => {
            const active = content.querySelector('.mud-tab-active');
            if (!active || Date.now() - started > 2000) {
                return;
            }

            const tabRect = active.getBoundingClientRect();
            const signature = `${Math.round(tabRect.left)}:${Math.round(tabRect.right)}`;

            if (signature === lastSignature) {
                stableCount++;
            } else {
                stableCount = 0;
                lastSignature = signature;
            }

            if (stableCount >= 1 && Date.now() - started > 100) {
                revealTab(active);
                return;
            }

            setTimeout(tick, 40);
        };

        tick();
    });
}

window.omniRichText = {
    editors: {},

    init: function (id, dotNetRef, initialHtml) {
        const element = document.getElementById(id);
        if (!element || this.editors[id]) {
            return;
        }

        const self = this;
        const quill = new Quill(element, {
            theme: "snow",
            placeholder: "",
            modules: {
                toolbar: {
                    container: "#" + id + "-toolbar",
                    handlers: {
                        image: function () {
                            self.triggerImageUpload(id + "-file");
                        },
                        undo: function () {
                            this.quill.history.undo();
                        },
                        redo: function () {
                            this.quill.history.redo();
                        }
                    }
                }
            }
        });

        if (initialHtml) {
            quill.clipboard.dangerouslyPasteHTML(initialHtml);
        }

        const entry = { quill: quill, dotNetRef: dotNetRef, suppress: false };
        this.editors[id] = entry;

        quill.on("text-change", function (delta, source) {
            if (source === "user" && !entry.suppress) {
                dotNetRef.invokeMethodAsync("OnTextChanged", quill.root.innerHTML);
            }
        });
    },

    destroy: function (id) {
        delete this.editors[id];
    },

    setHtml: function (id, html) {
        const entry = this.editors[id];
        if (!entry) {
            return;
        }

        entry.suppress = true;
        entry.quill.clipboard.dangerouslyPasteHTML(html || "");
        entry.suppress = false;
    },

    insertImage: function (id, url) {
        const entry = this.editors[id];
        if (!entry) {
            return;
        }

        const range = entry.quill.getSelection(true);
        entry.quill.insertEmbed(range ? range.index : 0, "image", url, "user");
    },

    triggerImageUpload: function (inputId) {
        const input = document.getElementById(inputId);
        if (input) {
            input.click();
        }
    }
};
