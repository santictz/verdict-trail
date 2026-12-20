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

# Only this computer may connect. curl exits with 7 when the connection is refused.
address=$( (hostname -I 2>/dev/null || ifconfig | awk '/inet / { print $2 }') | tr ' ' '\n' | grep -Ev '^127\.|:|^$' | head -n 1) || true
if [[ -z "$address" ]]; then
  echo "Skipped the network check: this computer has no other IPv4 address." >&2
  exit 0
fi
status=0
curl --silent --noproxy '*' --max-time 5 -H 'Host: localhost' "http://$address:${url##*:}/" -o /dev/null || status=$?
if (( status != 7 )); then
  echo "The dashboard must refuse connections to $address (curl exit code $status, expected 7)." >&2
  exit 1
fi
