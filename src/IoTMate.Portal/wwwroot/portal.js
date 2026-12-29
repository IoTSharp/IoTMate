const nav = document.querySelector("#nav");
const menu = document.querySelector(".mobile-menu");
function toggleMenu(open) {
  menu.setAttribute("aria-expanded", String(open));
  nav.classList.toggle("is-open", open);
}
menu.addEventListener("click", () => toggleMenu(!nav.classList.contains("is-open")));
document.addEventListener("keydown", e => {
  if (e.key === "Escape" && nav.classList.contains("is-open")) {
    toggleMenu(false);
    menu.focus();
  }
});

async function showSession() {
  let user, status = "在线工作台";
  try {
    const response = await fetch("/api/sonnet/user/profile", {
      credentials: "same-origin", cache: "no-store", signal: AbortSignal.timeout(8000)
    });
    if (response.ok) user = (await response.json()).data;
    if (user?.id) status = "已登录";
    else if (response.status === 401) status = "未登录";
  } catch { /* Keep the workbench link usable if the profile service is unavailable. */ }
  const signedIn = Boolean(user?.id);
  document.querySelectorAll("[data-session]").forEach(el => el.textContent = status);
  document.querySelectorAll(".header-session,.home-session-card").forEach(el => el.classList.toggle("is-signed-in", signedIn));
  document.querySelector("[data-account]").textContent = signedIn ? user.username || "工作台" : "登录或注册";
  const enter = document.querySelector("[data-enter]");
  if (enter) {
    enter.textContent = signedIn ? "打开工作台" : "去登录";
    document.querySelector("[data-detail]").textContent = signedIn ? "继续你的对话、图片创作和网页阅读" : "登录后即可对话、创作图片和阅读网页";
  }
}
window.addEventListener("pageshow", showSession);

const form = document.querySelector(".online-composer");
if (form) {
  const input = form.querySelector("textarea");
  const modes = document.querySelectorAll("[data-mode]");
  let mode = "chat";
  function choose(next) {
    mode = next;
    modes.forEach(button => {
      const selected = button.dataset.mode === next;
      button.classList.toggle("is-active", selected);
      button.setAttribute("aria-pressed", String(selected));
    });
    const image = next === "image";
    document.querySelector("#prompt-title").textContent = image ? "描述一张你想看到的图片" : "你想从哪里开始？";
    document.querySelector("#mode-label").textContent = (image ? "图片" : "文字") + "模式 · IoTMate 在线工作台";
    input.placeholder = image ? "画一张极简风格的产品海报" : "帮我把这个想法整理成一页产品方案";
  }
  modes.forEach(button => button.addEventListener("click", () => choose(button.dataset.mode)));
  document.querySelectorAll("[data-sample]").forEach(button => button.addEventListener("click", () => {
    choose(button.dataset.sample);
    input.value = button.textContent;
    input.focus();
  }));
  form.addEventListener("submit", e => {
    e.preventDefault();
    const prompt = input.value.trim();
    if (!prompt) return input.focus();
    try {
      sessionStorage.setItem("iotmate.pending_prompt", prompt);
    } catch {
      document.querySelector("#hint").textContent = "无法暂存草稿，请复制内容后打开工作台。";
      return;
    }
    location.assign("/workbench?mode=" + mode);
  });
}
