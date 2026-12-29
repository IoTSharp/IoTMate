"use strict";
const $ = selector => document.querySelector(selector);
const kinds = {prompt:"提示词", example:"范文", template:"文档模板", standard:"文档规范", document:"专业资料", skill:"技能", image:"作图样图", git:"Git 仓库"};
const modes = {chat:"问答", write:"写作", image:"作图", engineering:"客户端工程", all:"通用"};
const states = {pending:"待审核", approved:"已通过", rejected:"已驳回", withdrawn:"已撤回"};
const audience = {internal:"仅存档", public:"公开", private:"指定用户"};
const dialog = $("#editor"), edit = $("#edit"), field = name => edit.elements.namedItem(name);
let account, data, tab = "library", draft, busy = false;

function node(tag, text, style) {
  const n = document.createElement(tag);
  if (text != null) n.textContent = text;
  if (style) n.className = style;
  return n;
}
function action(label, fn, style) {
  const b = node("button", label, style);
  b.type = "button";
  b.onclick = () => perform(fn);
  return b;
}
function options(select, values, empty) {
  select.replaceChildren();
  if (empty) select.add(new Option(empty, ""));
  const list = Array.isArray(values) ? values.map(x => [x.id, x.name]) : Object.entries(values);
  list.forEach(([key, name]) => select.add(new Option(name, key)));
}
function message(text = "", ok = false) {
  const out = $(dialog.open ? "#error" : "#notice");
  out.textContent = text;
  out.classList.toggle("ok", ok);
}
async function perform(fn) {
  if (busy) return;
  busy = true;
  message();
  const button = document.activeElement;
  if (button instanceof HTMLButtonElement) button.disabled = true;
  try { await fn(); }
  catch (e) { message(e.name === "TimeoutError" ? "请求超时，请刷新核对结果后再操作。" : e.message); }
  finally { busy = false; if (button instanceof HTMLButtonElement) button.disabled = false; }
}
async function api(path, body) {
  const res = await fetch("/api/platform/" + path, {
    method: body === undefined ? "GET" : "POST", headers: {"Content-Type":"application/json","X-IoTMate-Request":"1"},
    credentials:"same-origin", cache:"no-store", body:JSON.stringify(body), signal:AbortSignal.timeout(115000)
  });
  if (res.status === 204) return;
  const result = await res.json().catch(() => null);
  if (!res.ok) {
    if (res.status === 401 || res.status === 403) gate();
    throw new Error(result?.message || "请求未完成，状态码 " + res.status);
  }
  return result;
}
function gate() {
  $("#gate").hidden = false;
  $("#console").hidden = $("nav").hidden = $("#exit").hidden = true;
  $("#actor").textContent = "";
  $("#results").replaceChildren();
  $("#detail").replaceChildren();
  dialog.close();
  edit.reset();
  data = account = draft = null;
}
async function enter(view) {
  if (view.user.role !== "admin") throw new Error("当前账户没有管理权限。请前往我的账户。");
  account = view.user;
  await refresh();
  $("#gate").hidden = true;
  $("#console").hidden = $("nav").hidden = $("#exit").hidden = false;
  $("#actor").textContent = account.email;
}
async function refresh() {
  data = await api("admin/dashboard");
  for (const [id, list, all] of [["sector",data.domains,"全部领域"], ["project",data.projects,"全部项目类型"]]) {
    const select = $("#" + id), old = select.value;
    options(select, list, all); select.value = old;
  }
  $("#pending").textContent = data.entries.filter(e => e.state === "pending").length;
  render();
}
function nameOf(list, id) { return list.find(x => x.id === id)?.name || "通用"; }
function email(id) { return data.users.find(x => x.user.id === id)?.user.email || "—"; }
function table(headers, rows, empty) {
  const t = node("table"), head = t.createTHead().insertRow(), body = t.createTBody();
  headers.forEach(label => head.append(node("th", label)));
  rows.forEach(row => {
    const tr = body.insertRow();
    row.forEach(cell => tr.insertCell().append(cell instanceof Node ? cell : String(cell)));
  });
  $("#results").replaceChildren(rows.length ? t : node("div", empty, "empty"));
}
function render() {
  const people = tab === "users", taxonomy = tab === "domains", review = tab === "review";
  $("#title").textContent = people ? "用户管理" : taxonomy ? "领域与项目类型" : review ? "待审核" : "知识库";
  $("#create").textContent = people ? "＋ 新建用户" : taxonomy ? "＋ 新增领域" : "＋ 新增资料";
  $("#filters").hidden = people || taxonomy;
  $("#state").hidden = review;
  if (people) {
    $("#summary").textContent = "共 " + data.users.length + " 个账户 · 权限变更会使已有平台会话失效。";
    return table(["账户","在线身份","默认领域","角色","操作"], data.users.map(({user,version}) => {
      const role = node("select"); role.ariaLabel = "角色";
      options(role, {user:"用户",admin:"管理员"}); role.value = user.role;
      const update = async enabled => {
        if (!confirm("确认修改 " + user.email + " 的角色或状态？")) { role.value = user.role; return; }
        await api("admin/users/" + user.id, {enabled, role:role.value, version});
        await refresh();
      };
      role.disabled = user.id === account.id;
      role.onchange = () => perform(() => update(user.enabled));
      return [user.email, user.linked ? "已绑定" : "本地", nameOf(data.domains,user.domain), role,
        role.disabled ? "当前用户" : action(user.enabled ? "停用" : "启用", () => update(!user.enabled))];
    }));
  }
  if (taxonomy) {
    $("#summary").textContent = "行业领域用于默认偏好和临时切换。工程项目类型仅在下载的客户端中使用。";
    return table(["分类","名称","专业方向"], [...data.domains.map(d => ["行业",d.name,"问答、写作、作图与工程"]),
      ...data.projects.map(p => ["项目",p.name,p.guidance])]);
  }
  const q = $("#q").value.trim().toLowerCase();
  const entries = data.entries.filter(e => (!review || e.state === "pending") &&
    (review || !$("#state").value || e.state === $("#state").value) &&
    (!$("#kind").value || e.kind === $("#kind").value) && (!$("#sector").value || e.domain === $("#sector").value) &&
    (!$("#project").value || e.projectType === $("#project").value) &&
    (!q || [e.title,e.text,e.source].some(s => s?.toLowerCase().includes(q))));
  $("#summary").textContent = "显示 " + entries.length + " / " + data.entries.length + " 条 · 只有通过审核且授权给用户的资料会参与生成。";
  table(["标题","资料类别","用途","领域 / 类型","范围","状态","操作"], entries.map(e => [
    e.title, kinds[e.kind], modes[e.mode], nameOf(data.domains,e.domain) + " / " + nameOf(data.projects,e.projectType),
    audience[e.visibility], node("span",states[e.state],"badge " + e.state), action(e.state === "pending" ? "审核" : "查看", () => inspect(e))
  ]), data.entries.length ? "当前筛选下没有资料。" : "知识库尚无资料。使用“新增资料”添加第一条内容。");
}
function show(id,title) {
  dialog.querySelectorAll("form,section").forEach(x => x.hidden = x.id !== id);
  $("#heading").textContent = title;
  $("#error").textContent = "";
  if (!dialog.open) dialog.showModal();
}
function inspect(e) {
  const panel = $("#detail");
  panel.replaceChildren(node("p", [kinds[e.kind],modes[e.mode],nameOf(data.domains,e.domain),nameOf(data.projects,e.projectType),
    audience[e.visibility],states[e.state],"v"+e.version].join(" · ")));
  if (e.members.length) panel.append(node("p","授权给 " + e.members.map(email).join("，")));
  if (e.image) { const img = node("img"); img.alt = e.title; img.src = e.image; panel.append(img); }
  panel.append(node("pre",e.text),node("p",[e.source,e.commit,e.filename].filter(Boolean).join(" · ")),
    node("small","SHA-256 " + e.digest),node("p","提交人 " + email(e.author) + " · 审核人 " + email(e.reviewer)),
    node("p",new Date(e.updated).toLocaleString() + " " + (e.note || "")));
  const note = node("input"); note.placeholder = "审核意见（选填）"; note.maxLength = 400;
  const actions = node("div",null,"actions");
  actions.append(action("编辑资料", () => prepare(e)));
  const choices = e.state === "pending" ? {rejected:"驳回",approved:"审核通过"} :
    e.state === "approved" ? {withdrawn:"撤回"} : {pending:"重新送审"};
  Object.entries(choices).forEach(([decision,label]) => actions.append(action(label, async () => {
    await save("admin/entries/" + e.id + "/review", {decision, version:e.version, note:note.value});
  }, decision === "approved" ? "primary" : "")));
  panel.append(note,actions);
  show("detail", e.title);
}
function setFormat() {
  const git = field("kind").value === "git", image = field("kind").value === "image";
  $("#revision").hidden = !git;
  field("commit").required = field("source").required = git;
  field("upload").required = (git || image) && !draft;
  field("upload").accept = git ? ".zip" : image ? ".png,.jpg,.jpeg" : ".md,.txt,.docx,.csv,.tsv,.adoc,.rst";
  $("#format").textContent = (git ? "选择与提交号对应的 Git ZIP 快照，最多 128 个文本源码或文档。" :
    image ? "选择 PNG 或 JPEG 样图。检索使用文字描述。" : "支持 DOCX、UTF-8 文本、Markdown、CSV、TSV、AsciiDoc、RST。") +
    " 附件上限 3 MiB。" + (draft?.image ? " 不选文件保留原样图。" : "");
  if (image) field("mode").value = "image";
  $("#scope").hidden = field("visibility").value !== "private";
}
function prepare(entry = null) {
  draft = entry;
  edit.reset();
  options(field("kind"), kinds);
  options(field("mode"), modes);
  options(field("projectType"),data.projects,"全部工程及线上");
  options(field("domain"),[{id:"*",name:"全部领域"},...data.domains]);
  options(field("members"),data.users.map(x => ({id:x.user.id,name:x.user.email})));
  if (entry) {
    ["title","kind","domain","mode","projectType","visibility","source","commit","text"].forEach(k => field(k).value = entry[k] || "");
    Array.from(field("members").options).forEach(o => o.selected = entry.members.includes(o.value));
  }
  setFormat();
  show("edit", entry ? "修订资料" : "新增资料");
}
function encode(file) {
  if (file.size > 3145728) throw new Error("文件超过 3 MiB。");
  return new Promise((resolve,reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result.split(",")[1]);
    reader.onerror = () => reject(new Error("文件读取失败。"));
    reader.readAsDataURL(file);
  });
}
async function save(path,payload) {
  await api(path,payload);
  dialog.close();
  await refresh();
  message("已保存。",true);
}
function submit(form, fn) {
  form.onsubmit = event => { event.preventDefault(); perform(() => fn(Object.fromEntries(new FormData(form)))); };
}
submit(edit,async values => {
  const file = values.upload;
  delete values.upload;
  values.projectType ||= null;
  values.members = Array.from(field("members").selectedOptions,o => o.value);
  if (draft) { values.id = draft.id; values.version = draft.version; }
  if (file.size) {
    values.filename = file.name;
    values.base64 = await encode(file);
  } else if (draft?.image && values.kind === "image") {
    values.filename = draft.filename;
    values.base64 = draft.image.split(",")[1];
  }
  await save("admin/entries",values);
});
submit($("#login"),async values => { $("#login").reset(); await enter(await api("login",values)); });
submit($("#newUser"),async values => { $("#newUser").reset(); await save("admin/users",values); });
submit($("#newDomain"),async values => { await save("admin/domains",values); $("#newDomain").reset(); });
field("kind").onchange = field("visibility").onchange = setFormat;
$("#create").onclick = () => tab === "users" ? show("newUser","新建用户") : tab === "domains" ? show("newDomain","新增行业领域") : prepare();
$("#connect").onclick = () => perform(async () => enter(await api("connect",{})));
$("#exit").onclick = () => perform(async () => { await api("logout",{}); gate(); });
$("#close").onclick = () => dialog.close();
$("#refresh").onclick = () => perform(refresh);
$("#filters").oninput = render;
options($("#kind"),kinds,"全部类别");
options($("#state"),states,"全部状态");
document.querySelectorAll("[data-tab]").forEach(button => button.onclick = () => {
  tab = button.dataset.tab;
  $("nav .active").classList.remove("active"); button.classList.add("active");
  $("#filters").querySelectorAll("input,select").forEach(x => x.value = "");
  message(); render();
});
perform(async () => {
  try { await enter(await api("me")); } catch (error) { if (account) throw error; }
});
