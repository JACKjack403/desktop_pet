const bridge = chrome.webview;
const settings = (() => {
  const $ = id => document.getElementById(id);
  const panel = $('poses'), direction = $('direction'), slider = $('size');
  const send = action => bridge.postMessage('ui/' + action);
  const buttons = selector => Array.from(document.querySelectorAll(selector));
  let sizes, noticeTimer, initialized = false;

  function hideMenu(focus) {
    panel.hidden = true;
    direction.setAttribute('aria-expanded', 'false');
    if (focus) direction.focus({preventScroll:true});
  }
  function showMenu() {
    panel.hidden = false;
    direction.setAttribute('aria-expanded', 'true');
    const rect = direction.getBoundingClientRect();
    panel.style.left = rect.right - panel.offsetWidth + 'px';
    panel.style.top = Math.min(rect.bottom+6, innerHeight-panel.offsetHeight-12) + 'px';
    panel.querySelector('[aria-pressed=true]').focus({preventScroll:true});
  }
  function notice(text) {
    clearTimeout(noticeTimer);
    $('notice').textContent = text;
    $('notice').hidden = false;
    noticeTimer = setTimeout(() => $('notice').hidden = true, 4800);
  }
  function progress() {
    const value = sizes[slider.value];
    slider.style.setProperty('--progress', (100*slider.value/slider.max) + '%');
    slider.setAttribute('aria-valuetext', value + ' 像素');
    $('sizeText').textContent = value + ' px';
  }
  function initialize(s) {
    sizes = s.sizes;
    slider.max = sizes.length-1;
    slider.addEventListener('input', () => {
      progress();
      send('size' + slider.value);
    });
    s.directions.forEach((name, i) => {
      const button = document.createElement('button');
      button.dataset.pose = i;
      button.title = name;
      button.setAttribute('aria-label', name);
      const angle = Math.atan2(Math.floor(i/3)-1, i%3-1) * 180/Math.PI;
      const icon = i === 4 ? '<circle cx="12" cy="12" r="5"/>' :
        '<path d="M4 12h16m-6-6 6 6-6 6" transform="rotate('+angle+' 12 12)"/>';
      button.innerHTML = '<svg viewBox="0 0 24 24">' + icon + '</svg>';
      panel.querySelector('.grid').append(button);
    });
    for (const button of buttons('[data-action]')) button.onclick = () => {
      send(button.dataset.action);
      if (button.dataset.action==='recover') notice('桌宠已移回主屏右下角');
    };
    for (const button of buttons('button[data-theme]')) button.onclick = () => send('theme' + button.dataset.theme);
    for (const button of buttons('[data-pose]')) button.onclick = () => {
      send('pose' + button.dataset.pose);
      hideMenu(true);
    };
    direction.onclick = () => panel.hidden ? showMenu() : hideMenu(true);
    document.addEventListener('pointerdown', e => {
      if (!panel.contains(e.target) && !direction.contains(e.target)) hideMenu(false);
    });
    document.addEventListener('focusin', e => {
      if (!panel.contains(e.target) && !direction.contains(e.target)) hideMenu(false);
    });
    window.addEventListener('blur', () => hideMenu(false));
    window.addEventListener('resize', () => hideMenu(false));
    document.addEventListener('keydown', e => {
      if (e.key==='Escape') {
        if (!panel.hidden) hideMenu(true);
        else send('hide');
      }
      if (!panel.hidden && e.target.dataset.pose !== undefined) {
        const offset = {ArrowLeft:-1,ArrowRight:1,ArrowUp:-3,ArrowDown:3}[e.key];
        if (offset) {
          e.preventDefault();
          const index = Number(e.target.dataset.pose);
          const next = index === -1 ? 4 : Math.max(-1,Math.min(8,index+offset));
          panel.querySelector('[data-pose="'+next+'"]').focus();
        }
      }
    });
    initialized = true;
  }

  function sync(s) {
    if (!initialized) initialize(s);
    const states = {keys:!s.pad, pad:s.pad, open:s.expression==='open', closed:s.expression==='closed', dynamic:s.expression==='dynamic',
      desktop:s.output==='desktop', both:s.output==='both', obs:s.output==='obs',
      top:s.top, through:s.through, feedback:!s.paused};
    $('obsStatus').textContent = s.outputError ? '输出启动失败' : s.output==='desktop' ? 'OBS 输出已关' :
      s.obsActive ? '浏览器源已连接' : '等待 OBS 连接';
    $('obsStatus').classList.toggle('live',s.obsActive);
    if (s.outputError) notice(s.outputError);
    for (const [key, value] of Object.entries(states)) {
      const button = document.querySelector('[data-action="'+key+'"]');
      button.setAttribute(button.role === 'switch' ? 'aria-checked' : 'aria-pressed', value);
    }
    $('preview').dataset.theme = s.theme;
    for (const button of buttons('button[data-theme]'))
      button.setAttribute('aria-pressed', Number(button.dataset.theme) === s.theme);
    for (const button of buttons('[data-pose]'))
      button.setAttribute('aria-pressed', Number(button.dataset.pose) === s.direction);
    panel.querySelector('[data-pose="-1"]').textContent = s.followName;
    $('directionName').textContent = s.direction < 0 ? s.followName : s.directions[s.direction];
    slider.value = sizes.indexOf(s.size);
    progress();
    $('status').textContent = s.paused ? '反馈已暂停' :
      s.pad ? (s.connected ? '手柄已连接' : '等待连接手柄') : '运行中';
    $('status').className = s.paused ? 'paused' : s.pad && !s.connected ? 'wait' : '';
  }
  return {sync,notice};
})();
