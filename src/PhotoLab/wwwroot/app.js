'use strict';

const form = document.getElementById('upload-form');
const fileInput = document.getElementById('file');
const filterSelect = document.getElementById('filter');
const uploadBtn = document.getElementById('upload-btn');
const genBtn = document.getElementById('gen-btn');
const message = document.getElementById('message');
const gallery = document.getElementById('gallery');
const empty = document.getElementById('empty');
const counter = document.getElementById('counter');
const viewer = document.getElementById('viewer');
const viewerImg = document.getElementById('viewer-img');

// W3C trace context: lets Jaeger link the browser request with the backend trace
function traceHeaders() {
  const hex = (n) => Array.from(crypto.getRandomValues(new Uint8Array(n)))
    .map((b) => b.toString(16).padStart(2, '0')).join('');
  return { traceparent: `00-${hex(16)}-${hex(8)}-01` };
}

async function api(path, options = {}) {
  const response = await fetch(path, {
    ...options,
    headers: { ...traceHeaders(), ...(options.headers || {}) }
  });
  if (!response.ok) {
    let text = `Помилка ${response.status}`;
    try {
      const body = await response.json();
      if (body.error) text = body.error;
    } catch (e) {
      // response without JSON body
    }
    throw new Error(text);
  }
  return response;
}

function showMessage(text, isError = false) {
  message.textContent = text;
  message.className = isError ? 'error' : '';
}

const statusLabels = {
  Pending: 'У черзі',
  Processing: 'Обробляється',
  Done: 'Готово',
  Failed: 'Помилка обробки'
};

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function renderCard(photo) {
  const card = el('article', 'card');

  const thumb = el('button', 'thumb');
  thumb.type = 'button';
  if (photo.status === 'Done') {
    const img = document.createElement('img');
    img.src = `/api/photos/${photo.id}/thumbnail`;
    img.alt = photo.fileName;
    img.loading = 'lazy';
    thumb.appendChild(img);
    thumb.classList.add('ready');
    thumb.setAttribute('aria-label', `Відкрити ${photo.fileName}`);
    thumb.addEventListener('click', () => {
      viewerImg.src = `/api/photos/${photo.id}/processed`;
      viewerImg.alt = photo.fileName;
      viewer.showModal();
    });
  } else {
    thumb.disabled = true;
    thumb.textContent = statusLabels[photo.status] || photo.status;
  }
  card.appendChild(thumb);

  const meta = el('div', 'meta');
  meta.appendChild(el('div', 'name', photo.fileName));

  const status = el('div', 'line');
  status.appendChild(el('span', `status ${photo.status}`, statusLabels[photo.status] || photo.status));
  if (photo.processingMs) {
    status.appendChild(document.createTextNode(`, ${Math.round(photo.processingMs)} мс`));
  }
  meta.appendChild(status);
  meta.appendChild(el('div', 'line', `Фільтр: ${photo.filter}`));

  if (photo.tags.length) {
    const tags = el('div', 'tags');
    photo.tags.forEach((t) => tags.appendChild(el('span', 'tag', t)));
    meta.appendChild(tags);
  }

  const remove = el('button', 'ghost remove', 'Видалити');
  remove.type = 'button';
  remove.addEventListener('click', async () => {
    try {
      await api(`/api/photos/${photo.id}`, { method: 'DELETE' });
      await refresh();
    } catch (err) {
      showMessage(err.message, true);
    }
  });
  meta.appendChild(remove);

  card.appendChild(meta);
  return card;
}

async function refresh() {
  try {
    const response = await api('/api/photos');
    const photos = await response.json();
    gallery.replaceChildren(...photos.map(renderCard));
    empty.hidden = photos.length > 0;
    const active = photos.filter((p) => p.status === 'Pending' || p.status === 'Processing').length;
    counter.textContent = photos.length
      ? `${photos.length} фото${active ? `, в обробці: ${active}` : ''}`
      : '';
  } catch (err) {
    showMessage(err.message, true);
  }
}

form.addEventListener('submit', async (event) => {
  event.preventDefault();
  const file = fileInput.files[0];
  if (!file) return;

  const data = new FormData();
  data.append('file', file);
  data.append('filter', filterSelect.value);

  uploadBtn.disabled = true;
  showMessage('Завантаження…');
  try {
    await api('/api/photos', { method: 'POST', body: data });
    showMessage('Фото в черзі на обробку.');
    form.reset();
    filterSelect.value = 'blur';
    await refresh();
  } catch (err) {
    showMessage(err.message, true);
  } finally {
    uploadBtn.disabled = false;
  }
});

genBtn.addEventListener('click', async () => {
  genBtn.disabled = true;
  showMessage('Генеруємо тестові фото…');
  try {
    await api(`/api/dev/generate?count=10&filter=${encodeURIComponent(filterSelect.value)}`, { method: 'POST' });
    showMessage('10 тестових фото додано в чергу.');
    await refresh();
  } catch (err) {
    showMessage(err.message, true);
  } finally {
    genBtn.disabled = false;
  }
});

document.getElementById('viewer-close').addEventListener('click', () => viewer.close());

refresh();
setInterval(refresh, 2500);
