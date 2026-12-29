// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
(function () {
    'use strict';

    const BUTTON_ATTR = 'data-anisync-btn';
    const SERIES_ATTR = 'data-anisync-series-id';

    function getItemIdFromHash() {
        const hash = window.location.hash || '';
        const qIndex = hash.indexOf('?');
        if (qIndex === -1) {
            return '';
        }
        const params = new URLSearchParams(hash.slice(qIndex + 1));
        return params.get('id') || '';
    }

    function createOverrideButton(item) {
        const button = document.createElement('button');
        button.setAttribute('is', 'emby-button');
        button.type = 'button';
        button.className = 'button-flat detailButton emby-button';
        button.title = 'Ani-Sync Overrides';
        button.setAttribute(BUTTON_ATTR, '1');
        button.setAttribute(SERIES_ATTR, item.Id || '');

        const content = document.createElement('div');
        content.className = 'detailButton-content';

        const icon = document.createElement('span');
        icon.className = 'material-icons detailButton-icon';
        icon.setAttribute('aria-hidden', 'true');
        icon.textContent = 'tune';

        content.appendChild(icon);
        button.appendChild(content);

        button.addEventListener('click', function () {
            const url = 'configurationpage?name=Ani-Sync&seriesId=' +
                encodeURIComponent(item.Id || '') +
                '&seriesName=' +
                encodeURIComponent(item.Name || '');

            if (window.Dashboard && typeof window.Dashboard.navigate === 'function') {
                window.Dashboard.navigate('/' + url, false);
            } else {
                window.location.hash = '#/' + url;
            }
        });

        return button;
    }

    async function injectButtonForPage(detailPage) {
        if (!detailPage || !window.ApiClient) {
            return;
        }

        const itemId = getItemIdFromHash();
        if (!itemId) {
            return;
        }

        const userId = ApiClient.getCurrentUserId();
        if (!userId) {
            return;
        }

        let item;
        try {
            item = await ApiClient.getItem(userId, itemId);
        } catch (_err) {
            return;
        }

        if (!item || item.Type !== 'Series') {
            const stale = detailPage.querySelector('[' + BUTTON_ATTR + ']');
            if (stale) {
                stale.remove();
            }
            return;
        }

        if (getItemIdFromHash() !== itemId) {
            return;
        }

        const buttonsContainer = detailPage.querySelector('.mainDetailButtons');
        if (!buttonsContainer) {
            return;
        }

        const existing = buttonsContainer.querySelector('[' + BUTTON_ATTR + ']');
        if (existing) {
            if (existing.getAttribute(SERIES_ATTR) === item.Id) {
                return;
            }
            existing.remove();
        }

        buttonsContainer.appendChild(createOverrideButton(item));
    }

    document.addEventListener('viewshow', function (e) {
        const target = e.target;
        if (!target) {
            return;
        }

        const detailPage = target.id === 'itemDetailPage'
            ? target
            : (target.closest ? target.closest('#itemDetailPage') : null);

        if (!detailPage) {
            return;
        }

        injectButtonForPage(detailPage);
    });
})();
