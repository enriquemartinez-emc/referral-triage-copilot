#!/bin/sh
# Downloads the model used for guideline search: BAAI/bge-small-en-v1.5, MIT license, 133 MB.
# The version is fixed and the files are verified, so every machine uses exactly the same model.
set -eu

target="${1:-$(dirname "$0")/../models/bge-small-en-v1.5}"
base="https://huggingface.co/BAAI/bge-small-en-v1.5/resolve/5c38ec7c405ec4b44b94cc5a9bb96e735b38267a"

mkdir -p "$target"
cd "$target"

cat > SHA256SUMS <<'EOF'
828e1496d7fabb79cfa4dcd84fa38625c0d3d21da474a00f08db0f559940cf35  model.onnx
07eced375cec144d27c900241f3e339478dec958f92fddbc551f295c992038a3  vocab.txt
EOF

if sha256sum -c SHA256SUMS >/dev/null 2>&1; then
  echo "The embedding model is already here."
  exit 0
fi

curl --fail --silent --show-error --location --retry 3 --output model.onnx "$base/onnx/model.onnx"
curl --fail --silent --show-error --location --retry 3 --output vocab.txt "$base/vocab.txt"
sha256sum -c SHA256SUMS
