document.querySelectorAll('form[data-confirm]').forEach((form) => form.addEventListener('submit', (event) => {
  if (!window.confirm(form.dataset.confirm)) event.preventDefault();
}));

document.querySelectorAll('.flash').forEach((element) => setTimeout(() => element.classList.add('fade'), 3500));

const menuButton = document.querySelector('.menu-toggle');
const mobileMenu = document.querySelector('.mobile-menu');
if (menuButton && mobileMenu) {
  const closeMenu = () => {
    menuButton.setAttribute('aria-expanded', 'false');
    menuButton.setAttribute('aria-label', 'Mở menu');
    mobileMenu.setAttribute('aria-hidden', 'true');
    mobileMenu.classList.remove('open');
  };
  menuButton.addEventListener('click', () => {
    const opening = menuButton.getAttribute('aria-expanded') !== 'true';
    menuButton.setAttribute('aria-expanded', String(opening));
    menuButton.setAttribute('aria-label', opening ? 'Đóng menu' : 'Mở menu');
    mobileMenu.setAttribute('aria-hidden', String(!opening));
    mobileMenu.classList.toggle('open', opening);
  });
  mobileMenu.querySelectorAll('a').forEach((link) => link.addEventListener('click', closeMenu));
  document.addEventListener('keydown', (event) => { if (event.key === 'Escape') closeMenu(); });
}

// Realtime notifications: Redis Pub/Sub on the server, Server-Sent Events in the browser.
if (window.EventSource) {
  const box = document.createElement('div');
  box.className = 'rt-toasts';
  box.setAttribute('aria-live', 'polite');
  document.body.appendChild(box);

  const showToast = (n) => {
    const toast = document.createElement('a');
    toast.className = `rt-toast ${n.kind || 'info'}`;
    if (n.url) toast.href = n.url;
    const title = document.createElement('strong');
    title.textContent = n.title || 'Thông báo';
    const message = document.createElement('p');
    message.textContent = n.message || '';
    const source = document.createElement('small');
    source.textContent = 'REALTIME • REDIS PUB/SUB';
    toast.append(title, message, source);
    box.prepend(toast);
    setTimeout(() => { toast.classList.add('fade'); setTimeout(() => toast.remove(), 450); }, 8000);
  };

  const stream = new EventSource('/thong-bao/stream');
  stream.onmessage = (event) => {
    try { showToast(JSON.parse(event.data)); } catch { /* ignore malformed event */ }
  };
}

document.querySelectorAll('img[data-fallback]').forEach((image) => image.addEventListener('error', () => {
  if (image.src.endsWith(image.dataset.fallback)) return;
  image.src = image.dataset.fallback;
}));
