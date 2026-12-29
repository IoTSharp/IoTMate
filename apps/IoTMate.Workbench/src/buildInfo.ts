export type BuildInfo = {
  version: string;
  release: string;
  commit: string | null;
  builtAt: string;
};

declare const __IOTMATE_BUILD__: BuildInfo;

export const buildInfo: BuildInfo = __IOTMATE_BUILD__;
