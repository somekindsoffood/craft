#!/usr/bin/env bash
set -euo pipefail

# 项目根目录 = 脚本所在目录
PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Unity 编辑器路径，可用环境变量 UNITY_BIN 覆盖
UNITY_BIN="${UNITY_BIN:-/Applications/Unity/Hub/Editor/6000.5.8f1/Unity.app/Contents/MacOS/Unity}"

echo "== 构建独立 macOS App =="
echo "项目目录: $PROJECT_DIR"
echo "Unity:     $UNITY_BIN"

"$UNITY_BIN" -batchmode -nographics -quit \
  -projectPath "$PROJECT_DIR" \
  -buildTarget StandaloneOSX \
  -executeMethod StandaloneBuildScript.BuildMacApp

echo "== 构建完成 =="
echo "产物: $PROJECT_DIR/Builds/Mac/Craft.app"
echo "启动: open \"$PROJECT_DIR/Builds/Mac/Craft.app\""
