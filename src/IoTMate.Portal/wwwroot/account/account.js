"use strict";
const $ = id => document.getElementById(id);
let challenge, busy = false;
function screen(name) {
  for (const id of ["login","challenge","profile"]) $(id).hidden = id !== name;
}
async function call(path, body) {
  const remote = path.startsWith("auth/");
  const res = await fetch((remote ? "/api/sonnet/" : "/api/platform/") + path, {
    method:body ? "POST" : "GET", credentials:"same-origin", cache:"no-store",
    headers:{"Content-Type":"application/json",[remote ? "X-IoTMate-Request" : "X-IoTMate-Request"]:"1"},
    body:body && JSON.stringify(body),signal:AbortSignal.timeout(30000)
  });
  const result = await res.json().catch(() => null);
  if (!res.ok) throw new Error(result?.message || "服务暂不可用，请稍后重试。");
  return remote ? result.data : result;
}
async function run(work) {
  if (busy) return;
  busy = true;
  $("notice").textContent = "";
  try { await work(); }
  catch (e) { $("notice").textContent = e.message; }
  finally { busy = false; }
}
function view({user,domains}) {
  screen("profile");
  $("admin").hidden = user.role !== "admin";
  $("email").textContent = user.email;
  $("connection").textContent = user.linked ? "已关联 sub2api 在线账户" : "独立账户。请先在工作台登录同邮箱的在线账户，再回到此页绑定。";
  $("link").hidden = user.linked;
  $("domain").replaceChildren(...domains.map(d => new Option(d.name,d.id,false,d.id === user.domain)));
}
async function online(path,input) {
  const result = await call(path,input);
  if (result.requires_2fa) { challenge = result.temp_token; screen("challenge"); return; }
  challenge = null;
  screen("login");
  $("method").value = "local";
  view(await call("connect",{}));
}
$("login").onsubmit = e => {
  e.preventDefault();
  const data = Object.fromEntries(new FormData(e.target));
  e.target.elements.password.value = "";
  run(async () => $("method").value === "local" ? view(await call("login",data)) : online("auth/login",data));
};
$("challenge").onsubmit = e => {
  e.preventDefault();
  const totp_code = e.target.elements.code.value;
  e.target.reset();
  run(() => online("auth/login/2fa",{temp_token:challenge, totp_code}));
};
$("link").onclick = () => run(async () => {
  if (confirm("允许当前同邮箱在线账户登录此 IoTMate 账户并使用其权限？")) view(await call("link",{}));
});
$("profile").onsubmit = e => {
  e.preventDefault();
  run(async () => { await call("domain",{domain:$("domain").value}); $("notice").textContent = "默认领域已保存。"; });
};
$("savePassword").onclick = () => run(async () => {
  const password = $("localPassword").value;
  if (password.length < 12) throw new Error("本地密码需 12 至 128 个字符。");
  await call("password",{password});
  $("localPassword").value = "";
  $("notice").textContent = "IoTMate 本地密码已保存。";
});
$("logout").onclick = () => run(async () => {
  await call("logout",{});
  screen("login");
  $("admin").hidden = true;
  try { await call("auth/logout",{}); } catch { $("notice").textContent = "请在工作台确认在线账户是否已退出。"; }
});
run(async () => {
  try { view(await call("me")); }
  catch {
    try { view(await call("connect",{})); }
    catch { screen("login"); }
  }
});
