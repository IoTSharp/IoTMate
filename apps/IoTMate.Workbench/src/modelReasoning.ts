export const reasoningEfforts = ["none", "minimal", "low", "medium", "high", "xhigh", "max"] as const;
export type ReasoningEffort = typeof reasoningEfforts[number];
export type ReasoningChoice = ReasoningEffort | "default";
export type ReasoningCapabilityStatus = "supported" | "unsupported" | "not-applicable" | "unconfirmed";

export type ReasoningCapability = {
  status: ReasoningCapabilityStatus;
  efforts: ReasoningEffort[];
  defaultEffort?: ReasoningEffort;
  source?: string;
};

export type ModelReasoningMetadata = {
  reasoning_efforts?: unknown;
  default_reasoning_effort?: unknown;
  reasoning_effort_default?: unknown;
  supported_parameters?: unknown;
  reasoning?: { efforts?: unknown; effort?: { supported?: unknown; values?: unknown; default?: unknown } };
};

const effortSet = new Set<string>(reasoningEfforts);
const supported = (efforts: ReasoningEffort[], defaultEffort: ReasoningEffort | undefined, source: string): ReasoningCapability => ({
  status: "supported",
  efforts,
  defaultEffort,
  source,
});
const noChatEffort: ReasoningCapability = { status: "not-applicable", efforts: [] };
const unsupported: ReasoningCapability = { status: "unsupported", efforts: [] };
const unknown: ReasoningCapability = { status: "unconfirmed", efforts: [] };

const documentedProfiles: Record<string, ReasoningCapability> = {
  "gpt-6-astra": supported(["low", "medium", "high", "xhigh", "max"], undefined, "https://developers.openai.com/api/docs/models/gpt-6-astra"),
  "gpt-6": supported(["low", "medium", "high", "xhigh", "max"], undefined, "https://developers.openai.com/api/docs/models/gpt-6-astra"),
  "gpt-6.1-sol": supported(["low", "medium", "high", "xhigh", "max"], "medium", "https://developers.openai.com/api/docs/models/gpt-6.1-sol"),
  "gpt-5.6": supported(["none", "low", "medium", "high", "xhigh", "max"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.6-sol"),
  "gpt-5.6-sol": supported(["none", "low", "medium", "high", "xhigh", "max"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.6-sol"),
  "gpt-5.6-terra": supported(["none", "low", "medium", "high", "xhigh", "max"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.6-terra"),
  "gpt-5.6-luna": supported(["none", "low", "medium", "high", "xhigh", "max"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.6-luna"),
  "gpt-5.5": supported(["none", "low", "medium", "high", "xhigh"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.5"),
  "gpt-5.5-pro": supported(["medium", "high", "xhigh"], "high", "https://developers.openai.com/api/docs/models/gpt-5.5-pro"),
  "gpt-5.4": supported(["none", "low", "medium", "high", "xhigh"], "none", "https://developers.openai.com/api/docs/models/gpt-5.4"),
  "gpt-5.4-pro": supported(["medium", "high", "xhigh"], "medium", "https://developers.openai.com/api/docs/models/gpt-5.4-pro"),
  "gpt-5.2": supported(["none", "low", "medium", "high", "xhigh"], "none", "https://developers.openai.com/api/docs/models/gpt-5.2"),
  "gpt-5.2-pro": supported(["medium", "high", "xhigh"], undefined, "https://developers.openai.com/api/docs/models/gpt-5.2-pro"),
  "gpt-5.1": supported(["none", "low", "medium", "high"], "none", "https://developers.openai.com/api/docs/models/gpt-5.1"),
  "gpt-5": supported(["minimal", "low", "medium", "high"], "medium", "https://developers.openai.com/api/docs/models/gpt-5"),
  "gpt-5-mini": supported(["minimal", "low", "medium", "high"], "medium", "https://developers.openai.com/cookbook/examples/gpt-5/gpt-5_new_params_and_tools"),
  "gpt-5-nano": supported(["minimal", "low", "medium", "high"], "medium", "https://developers.openai.com/cookbook/examples/gpt-5/gpt-5_new_params_and_tools"),
  "gpt-4o": unsupported,
};

function normalizeEfforts(value: unknown): ReasoningEffort[] | null {
  if (!Array.isArray(value) || !value.every(item => typeof item === "string")) return null;
  return [...new Set(value.map(item => item.toLowerCase()).filter((item): item is ReasoningEffort => effortSet.has(item)))];
}

function normalizeEffort(value: unknown): ReasoningEffort | undefined {
  return typeof value === "string" && effortSet.has(value.toLowerCase()) ? value.toLowerCase() as ReasoningEffort : undefined;
}

function capabilityFromApi(metadata?: ModelReasoningMetadata): ReasoningCapability | null {
  if (!metadata) return null;
  const effortList = normalizeEfforts(metadata.reasoning_efforts ?? metadata.reasoning?.efforts ?? metadata.reasoning?.effort?.values);
  if (effortList) {
    if (!effortList.length) return { status: "unsupported", efforts: [] };
    return {
      status: "supported",
      efforts: effortList,
      defaultEffort: normalizeEffort(metadata.default_reasoning_effort ?? metadata.reasoning_effort_default ?? metadata.reasoning?.effort?.default),
    };
  }
  if (metadata.reasoning?.effort?.supported === false) return { status: "unsupported", efforts: [] };
  if (Array.isArray(metadata.supported_parameters)) {
    const supportsEffort = metadata.supported_parameters.some(value => typeof value === "string" && value.toLowerCase() === "reasoning_effort");
    if (!supportsEffort) return { status: "unsupported", efforts: [] };
  }
  return null;
}

export function reasoningCapabilityForModel(modelId: string, metadata?: ModelReasoningMetadata, mode?: "chat" | "image"): ReasoningCapability {
  if (mode === "image" || modelId.toLowerCase().startsWith("gpt-image-")) return noChatEffort;
  const liveCapability = capabilityFromApi(metadata);
  if (liveCapability) return liveCapability;
  return documentedProfiles[modelId.toLowerCase()] || unknown;
}

export const reasoningEffortLabels: Record<ReasoningEffort, string> = {
  none: "关闭",
  minimal: "最少",
  low: "低",
  medium: "中",
  high: "高",
  xhigh: "极高",
  max: "最大",
};

export function reasoningChoiceLabel(capability: ReasoningCapability) {
  if (!capability.defaultEffort) return "默认（服务端）";
  return `默认（${reasoningEffortLabels[capability.defaultEffort]}）`;
}
