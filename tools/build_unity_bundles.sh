#!/usr/bin/env bash
# Build local PC & Android AssetBundles for Injection Mold Protocol using either
# the modern Unity CLI (`unity`) or fallback `Unity -batchmode`.
set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "$0")/shader_bundle" && pwd)"
MODE="${1:-all}" # pc | android | all

if command -v unity >/dev/null 2>&1; then
  echo "[IMP] Checking Unity CLI & live Editor status..."
  unity status --format json || true
  if unity status --format json 2>/dev/null | grep -q '"ready"'; then
    CURSOR="$(unity command console status --caller plugin --skill unity-cli --format json || true)"
    case "$MODE" in
      pc)
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildPC
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildSpritesPC || true
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildAudioPC || true
        ;;
      android)
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildAndroid
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildSpritesAndroid || true
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildAudioAndroid || true
        ;;
      all)
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildAll
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildSpritesPC || true
        unity command --caller plugin --skill unity-cli --project-path "$PROJECT_DIR" BuildImpShaderBundle.BuildSpritesAndroid || true
        ;;
    esac
    unity command console status --caller plugin --skill unity-cli --format json || true
    exit 0
  fi
fi

UNITY_BIN="${UNITY_BIN:-Unity}"
run_batch() {
  local method="$1"
  echo "[IMP] Running $UNITY_BIN -batchmode -quit -executeMethod $method"
  "$UNITY_BIN" -batchmode -quit -projectPath "$PROJECT_DIR" -executeMethod "$method"
}

case "$MODE" in
  pc)
    run_batch BuildImpShaderBundle.BuildPC
    run_batch BuildImpShaderBundle.BuildSpritesPC || true
    run_batch BuildImpShaderBundle.BuildAudioPC || true
    ;;
  android)
    run_batch BuildImpShaderBundle.BuildAndroid
    run_batch BuildImpShaderBundle.BuildSpritesAndroid || true
    run_batch BuildImpShaderBundle.BuildAudioAndroid || true
    ;;
  all)
    run_batch BuildImpShaderBundle.BuildAll
    run_batch BuildImpShaderBundle.BuildSpritesPC || true
    run_batch BuildImpShaderBundle.BuildSpritesAndroid || true
    ;;
  *)
    echo "Usage: $0 [pc|android|all]" >&2
    exit 2
    ;;
esac
