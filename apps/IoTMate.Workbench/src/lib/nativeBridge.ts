export type NativeWorkspaceSelection = {
  cancelled: boolean;
  rootPath?: string;
  projectName?: string;
  fileCount?: number;
};

type NativeWebBridge = {
  invoke: (handler: string, data?: unknown) => Promise<unknown>;
  on?: (eventName: string, callback: (data: unknown) => void) => void;
  window?: {
    minimize: () => Promise<unknown>;
    maximize: () => Promise<unknown>;
    close: () => Promise<unknown>;
    startDrag: (data?: unknown) => Promise<unknown>;
    showSystemMenu: (data?: unknown) => Promise<unknown>;
  };
};

declare global {
  interface Window {
    nativeWeb?: NativeWebBridge;
  }
}

export function hasNativeClient(): boolean {
  return typeof window !== "undefined" && typeof window.nativeWeb?.invoke === "function";
}

/** The desktop host marks its document so the web app can keep one client-only surface. */
export function isClientSurface(): boolean {
  return hasNativeClient() || (typeof window !== "undefined" && new URLSearchParams(window.location.search).get("ui_mode") === "client");
}

export async function selectLocalWorkspace(): Promise<NativeWorkspaceSelection> {
  if (!hasNativeClient()) {
    throw new Error("当前是网页模式，请使用 IoTMate 桌面客户端选择本地项目。");
  }
  return (await window.nativeWeb!.invoke("workspace.select")) as NativeWorkspaceSelection;
}
