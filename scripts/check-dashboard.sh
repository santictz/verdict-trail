#!/usr/bin/env bash
# Smoke test a running local dashboard, including the generated Blazor assets.
set -euo pipefail
url=http://127.0.0.1:5188
html=$(curl --fail --silent --show-error "$url/")
for pattern in '_framework/blazor.web.[a-z0-9]*.js' 'verdict-trail-web.[a-z0-9]*.styles.css' 'verdict-trail.[a-z0-9]*.css' \
  'favicon.[a-z0-9]*.ico' 'verdict-trail-mark.[a-z0-9]*.svg'; do
  path=$(printf '%s' "$html" | grep -Eo "(href|src)=\"$pattern\"" | cut -d'"' -f2)
  curl --fail --silent --show-error "$url/$path" -o /dev/null
done
test "$(curl --silent --output /dev/null --write-out '%{http_code}' -H 'Host: invalid.example' "$url/")" = 400

# Only the dashboard's own page may open the interactive connection.
negotiate() {
  curl --silent --output /dev/null --write-out '%{http_code}' -X POST -H "Origin: $1" "$url/_blazor/negotiate?negotiateVersion=1"
}
test "$(negotiate "$url")" = 200
test "$(negotiate https://attacker.example)" = 403

# Every socket of the process that serves the dashboard must be loopback, not only the dashboard port:
# a 400 for a foreign Host proves nothing about where the process listens.
if command -v lsof >/dev/null; then
  pid=$(lsof -nP -iTCP:"${url##*:}" -sTCP:LISTEN -t | head -n 1) || true
  sockets=$(lsof -nP -a -p "$pid" -iTCP -sTCP:LISTEN -Fn | sed -n 's/^n//p') || true
  if [[ -z "$sockets" ]] || printf '%s\n' "$sockets" | grep -Ev '^(127\.0\.0\.1|\[::1\]):[0-9]+$' >/dev/null; then
    echo "The dashboard process must listen only on loopback. It listens on:" >&2
    printf '%s\n' "${sockets:-nothing found}" >&2
    exit 1
  fi
else
  echo "Skipped the listening socket check: lsof is not installed." >&2
fi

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
