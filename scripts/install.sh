#!/usr/bin/env bash
set -euo pipefail

# MakoKaraGenerator-MkfxDevKit 单文件 CLI（mkfx）一键安装脚本（Linux x64）
# 用法：
#   ./scripts/install.sh
#   MKFX_VERSION=v0.1.0 ./scripts/install.sh
#   MKFX_MIRROR=https://ghfast.top/ ./scripts/install.sh

REPO="${MKFX_REPO:-Zydr114/MakoKaraGenerator-MkfxDevKit}"
VERSION="${MKFX_VERSION:-latest}"
MIRROR="${MKFX_MIRROR:-}"
INSTALL_DIR="${MKFX_INSTALL_DIR:-$HOME/.local/bin}"

ARCH="$(uname -m)"
OS="$(uname -s)"
if [[ "$OS" != "Linux" ]]; then
  echo "错误：本脚本仅支持 Linux x64（当前系统：$OS）。Windows 请使用 scripts/install.ps1。" >&2
  exit 1
fi
if [[ "$ARCH" != "x86_64" && "$ARCH" != "amd64" ]]; then
  echo "错误：当前仅提供 linux-x64 预编译包（检测到架构：$ARCH）。" >&2
  exit 1
fi

ASSET="mkfx-linux-x64.tar.gz"
if [[ "$VERSION" == "latest" ]]; then
  BASE_URL="${MIRROR}https://github.com/${REPO}/releases/latest/download"
else
  BASE_URL="${MIRROR}https://github.com/${REPO}/releases/download/${VERSION}"
fi

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

echo "正在下载 ${BASE_URL}/${ASSET} ..."
curl -fsSL --retry 3 --connect-timeout 15 --max-time 180 "${BASE_URL}/${ASSET}" -o "${TMP_DIR}/${ASSET}"

if curl -fsSL --connect-timeout 10 --max-time 30 "${BASE_URL}/SHA256SUMS.txt" -o "${TMP_DIR}/SHA256SUMS.txt" 2>/dev/null; then
  EXPECTED="$(grep " ${ASSET}\$" "${TMP_DIR}/SHA256SUMS.txt" | awk '{print $1}' || true)"
  if [[ -n "$EXPECTED" ]]; then
    ACTUAL="$(sha256sum "${TMP_DIR}/${ASSET}" | awk '{print $1}')"
    if [[ "$EXPECTED" != "$ACTUAL" ]]; then
      echo "错误：SHA-256 校验不匹配！期望 $EXPECTED，实际 $ACTUAL" >&2
      exit 1
    fi
    echo "SHA-256 校验通过：${ACTUAL:0:16}..."
  fi
fi

tar -xzf "${TMP_DIR}/${ASSET}" -C "${TMP_DIR}"
mkdir -p "${INSTALL_DIR}"
install -m 0755 "${TMP_DIR}/mkfx" "${INSTALL_DIR}/mkfx"

echo "已安装 mkfx 到：${INSTALL_DIR}/mkfx"
if ! command -v mkfx >/dev/null 2>&1; then
  echo "提示：请将 ${INSTALL_DIR} 加入 PATH，例如："
  echo "  export PATH=\"${INSTALL_DIR}:\$PATH\""
fi
"${INSTALL_DIR}/mkfx" --version
