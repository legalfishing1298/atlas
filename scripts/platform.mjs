const operatingSystems = { darwin: "osx", win32: "win", linux: "linux" };
const architectures = { x64: "x64", arm64: "arm64" };

export function runtimeIdentifier(
  platform = process.platform,
  architecture = process.arch,
) {
  const system = operatingSystems[platform];
  const cpu = architectures[architecture];
  if (!system || !cpu)
    throw new Error(
      `Unsupported Atlas build host: ${platform}/${architecture}`,
    );
  return `${system}-${cpu}`;
}

export function requireSteamOsBuildHost(
  platform = process.platform,
  architecture = process.arch,
) {
  if (platform !== "linux" || architecture !== "x64") {
    throw new Error(
      "SteamOS packages must be built and tested on a Linux x64 host. Cross-building an AppImage from this machine is intentionally disabled.",
    );
  }
}
