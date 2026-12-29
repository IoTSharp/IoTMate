import { useEffect, useState, type MouseEvent } from "react";
import { Copy, Maximize2, Minus, X } from "lucide-react";
import { isClientSurface } from "./lib/nativeBridge";

type WindowStatePayload = {
  state?: string;
  isMaximized?: boolean;
};

function invokeWindow(action: "minimize" | "maximize" | "close") {
  const nativeWindow = window.nativeWeb?.window;
  const method = nativeWindow?.[action];
  if (method) {
    void method();
    return;
  }
  void window.nativeWeb?.invoke(`window.${action}`);
}

export default function NativeWindowChrome() {
  const [isMaximized, setIsMaximized] = useState(true);

  const toggleMaximizeFromTitle = (event: MouseEvent<HTMLElement>) => {
    // NativeWebHost handles this event during capture for frameless windows.
    // Keep the page-level fallback mutually exclusive so the two handlers
    // cannot maximize and immediately restore the same window.
    if (event.defaultPrevented) return;
    event.preventDefault();
    invokeWindow("maximize");
  };

  useEffect(() => {
    const bridge = window.nativeWeb;
    if (!isClientSurface() || !bridge?.on) return;
    bridge.on("window.stateChanged", data => {
      const state = data as WindowStatePayload;
      setIsMaximized(state.isMaximized === true || state.state === "maximized");
    });
  }, []);

  return <header className="native-window-chrome" native-web-drag="true">
    <div className="native-window-chrome-title" native-web-drag="true" onDoubleClick={toggleMaximizeFromTitle}>
      <span className="native-window-chrome-title-mark" aria-hidden="true" />
      <span className="native-window-chrome-title-copy"><strong>IoTMate</strong> 工作台</span>
      <span className="native-window-chrome-context">DESKTOP CLIENT</span>
    </div>
    <div className="native-window-chrome-actions" native-web-no-drag="true">
      <button type="button" onClick={() => invokeWindow("minimize")} aria-label="最小化窗口" native-web-no-drag="true"><Minus size={15} /></button>
      <button type="button" onClick={() => invokeWindow("maximize")} aria-label={isMaximized ? "还原窗口" : "最大化窗口"} native-web-no-drag="true">{isMaximized ? <Copy size={14} /> : <Maximize2 size={14} />}</button>
      <button type="button" className="is-close" onClick={() => invokeWindow("close")} aria-label="关闭窗口" native-web-no-drag="true"><X size={15} /></button>
    </div>
  </header>;
}
