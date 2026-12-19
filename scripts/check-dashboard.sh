#!/usr/bin/env bash
# Smoke test a running local dashboard, including the generated Blazor assets.
set -euo pipefail
url=http://127.0.0.1:5188
html=$(curl --fail --silent --show-error "$url/")
for pattern in '_framework/blazor.web.[a-z0-9]*.js' 'verdict-trail-web.[a-z0-9]*.styles.css' 'verdict-trail.[a-z0-9]*.css'; do
  path=$(printf '%s' "$html" | grep -Eo "(href|src)=\"$pattern\"" | cut -d'"' -f2)
  curl --fail --silent --show-error "$url/$path" -o /dev/null
done
test "$(curl --silent --output /dev/null --write-out '%{http_code}' -H 'Host: invalid.example' "$url/")" = 400
