import type { CSSProperties } from "react";

export type IoTMateThemeId = "mist" | "sage" | "lavender" | "amber" | "forest" | "coral";

export type IoTMateTheme = {
  id: IoTMateThemeId;
  label: string;
  detail: string;
  accent: string;
  accentStrong: string;
  accentSoft: string;
  canvas: string;
  canvasSoft: string;
  surface: string;
  ink: string;
  muted: string;
  sidebar: string;
  sidebarSoft: string;
  background: string;
  swatch: string;
};

export const iotmateThemes: IoTMateTheme[] = [
  {
    id: "mist",
    label: "雾蓝",
    detail: "清透、安静、偏科技",
    accent: "#54b9de",
    accentStrong: "#1765a6",
    accentSoft: "#dff3f8",
    canvas: "#edf8fa",
    canvasSoft: "#d9eef2",
    surface: "rgba(255, 255, 255, .78)",
    ink: "#173248",
    muted: "#6e8490",
    sidebar: "#152a3c",
    sidebarSoft: "#1b3b51",
    background: "/themes/iotmate-mist.svg",
    swatch: "linear-gradient(135deg,#dff7fb,#61c5e2 48%,#214d9f)",
  },
  {
    id: "sage",
    label: "鼠尾草",
    detail: "自然、柔和、留白感",
    accent: "#79a886",
    accentStrong: "#3e7057",
    accentSoft: "#e2efe2",
    canvas: "#f2f4ec",
    canvasSoft: "#e2eadc",
    surface: "rgba(255, 255, 250, .8)",
    ink: "#294338",
    muted: "#73877a",
    sidebar: "#263d35",
    sidebarSoft: "#345748",
    background: "/themes/iotmate-sage.svg",
    swatch: "linear-gradient(135deg,#f3f1e5,#a9c7a7 54%,#416a54)",
  },
  {
    id: "lavender",
    label: "薰衣草",
    detail: "轻盈、浪漫、带一点戏剧感",
    accent: "#b183c9",
    accentStrong: "#745087",
    accentSoft: "#f0e5f5",
    canvas: "#f6f1f8",
    canvasSoft: "#eadcef",
    surface: "rgba(255, 252, 255, .8)",
    ink: "#402c4c",
    muted: "#887991",
    sidebar: "#322743",
    sidebarSoft: "#503d64",
    background: "/themes/iotmate-lavender.svg",
    swatch: "linear-gradient(135deg,#f4eafa,#bf8dd0 55%,#6b477d)",
  },
  {
    id: "amber",
    label: "琥珀",
    detail: "温暖、成熟、像纸张和阳光",
    accent: "#d28d5b",
    accentStrong: "#98533c",
    accentSoft: "#f8e8d7",
    canvas: "#faf4ea",
    canvasSoft: "#f0e1cc",
    surface: "rgba(255, 252, 245, .82)",
    ink: "#4d332b",
    muted: "#8f776b",
    sidebar: "#49342e",
    sidebarSoft: "#6c493b",
    background: "/themes/iotmate-amber.svg",
    swatch: "linear-gradient(135deg,#fbf1df,#d49a64 58%,#8c4c3e)",
  },
  {
    id: "forest",
    label: "森林",
    detail: "沉静、克制、带一点植物感",
    accent: "#78aa8f",
    accentStrong: "#39705a",
    accentSoft: "#dceee2",
    canvas: "#edf4ed",
    canvasSoft: "#d6e5d9",
    surface: "rgba(250, 255, 250, .8)",
    ink: "#23463a",
    muted: "#6d8778",
    sidebar: "#173a31",
    sidebarSoft: "#275a48",
    background: "/themes/iotmate-forest.svg",
    swatch: "linear-gradient(135deg,#dceee1,#6a9d82 55%,#234d3e)",
  },
  {
    id: "coral",
    label: "珊瑚",
    detail: "明快、热烈、适合创作模式",
    accent: "#e17370",
    accentStrong: "#a33c4e",
    accentSoft: "#fde1da",
    canvas: "#fff2ee",
    canvasSoft: "#f6d8d0",
    surface: "rgba(255, 252, 248, .82)",
    ink: "#522e35",
    muted: "#92777b",
    sidebar: "#4a2636",
    sidebarSoft: "#713546",
    background: "/themes/iotmate-coral.svg",
    swatch: "linear-gradient(135deg,#fff0ea,#e47672 55%,#8c2f48)",
  },
];

const themeStoragePrefix = "iotmate.workbench.theme.v1";

export const themeFor = (id: string | null | undefined) => iotmateThemes.find(theme => theme.id === id) || iotmateThemes[0];
export const readTheme = (userId: number | string) => themeFor(localStorage.getItem(`${themeStoragePrefix}.${userId}`)).id;
export const writeTheme = (userId: number | string, themeId: IoTMateThemeId) => localStorage.setItem(`${themeStoragePrefix}.${userId}`, themeId);

export function themeStyle(theme: IoTMateTheme): CSSProperties {
  return {
    "--iotmate-theme-accent": theme.accent,
    "--iotmate-theme-accent-strong": theme.accentStrong,
    "--iotmate-theme-accent-soft": theme.accentSoft,
    "--iotmate-theme-canvas": theme.canvas,
    "--iotmate-theme-canvas-soft": theme.canvasSoft,
    "--iotmate-theme-surface": theme.surface,
    "--iotmate-theme-ink": theme.ink,
    "--iotmate-theme-muted": theme.muted,
    "--iotmate-theme-sidebar": theme.sidebar,
    "--iotmate-theme-sidebar-soft": theme.sidebarSoft,
    "--iotmate-theme-background": `url("${theme.background}")`,
  } as CSSProperties;
}
