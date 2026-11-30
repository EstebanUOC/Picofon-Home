#!/usr/bin/env bash
# Genera el AAB firmado de Picofon para Google Play.
#
# Las contraseñas del keystore se leen de ~/.picofon/android-signing.env
# (fuera del repo, permisos 600), con dos líneas:
#   KEYSTORE_PASS=...
#   KEYALIAS_PASS=...   (opcional; si falta se usa KEYSTORE_PASS)
# Este script no las imprime.
#
# Uso: tools/android/build_android.sh
# Resultado: "Picofon Home/BUILD/Picofon-<versión>-<código>.aab", copiado a ~/Desktop.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PROJECT="$ROOT/Picofon Home"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity}"
SECRETS="${PICOFON_ANDROID_SECRETS:-$HOME/.picofon/android-signing.env}"
LOG="${LOG:-$HOME/Desktop/picofon-android-build.log}"

if [[ ! -f "$SECRETS" ]]; then
  echo "Falta $SECRETS" >&2
  exit 1
fi

set -a
# shellcheck disable=SC1090
source "$SECRETS"
set +a

# Un keystore PKCS12 (el de Picofon) no admite contraseña de clave distinta:
# la del alias es la del keystore. Solo un JKS (cabecera FEEDFEED) usa KEYALIAS_PASS.
KEYSTORE_FILE="$PROJECT/Release/Keystore/picofon-release.keystore"
if [[ "$(head -c 4 "$KEYSTORE_FILE" | xxd -p)" != "feedfeed" ]]; then
  unset KEYALIAS_PASS
fi

"$UNITY" -batchmode -quit -nographics -projectPath "$PROJECT" -buildTarget Android \
  -executeMethod BuildScript.BuildAndroidRelease -logFile "$LOG"

AAB="$(ls -t "$PROJECT"/BUILD/Picofon-*.aab | head -1)"
cp "$AAB" "$HOME/Desktop/"
echo "AAB: $HOME/Desktop/$(basename "$AAB")"

# Unity puede tocar ProjectSettings y addressables al cambiar de plataforma:
# revisar `git status` y revertir esos cambios antes de commitear.
