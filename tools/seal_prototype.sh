#!/usr/bin/env bash
# Only a public X.509 certificate reaches CI. The owner keeps the private key.
set -euo pipefail
[[ ${GITHUB_ACTIONS:-} == true && -n ${RUNNER_TEMP:-} && -n ${REVIEW_CERT:-} ]] || exit 2
cd "$RUNNER_TEMP"
printf '%s' "$REVIEW_CERT" | openssl base64 -A -d > review.pem
openssl x509 -in review.pem -noout -fingerprint -sha256
case "$1" in
  views)
    python3 -m zipfile -c views.zip landscape/views/*.jpg
    input=views.zip ;;
  arm64)
    case "${2:-landscape}" in
      landscape) input=build/Skifia-Prototype-A.zip ;;
      inventory) input=build/Skifia-Prototype-B.zip ;;
      *) exit 2 ;;
    esac ;;
  *) exit 2 ;;
esac
shasum -a 256 "$input"
openssl cms -encrypt -binary -aes256 -in "$input" -outform DER -out "$1.cms" review.pem
