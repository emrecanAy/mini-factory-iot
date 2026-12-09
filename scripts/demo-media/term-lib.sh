# Shared helpers for the terminal recordings: show a command as if typed, then really run it.
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
prompt() { printf '\033[1;32m~/mini-factory-iot\033[0m $ '; }
type_out() { local s="$1"; for ((i = 0; i < ${#s}; i++)); do printf '%s' "${s:i:1}"; sleep 0.025; done; echo; sleep 0.4; }
comment() { printf '\033[2m# %s\033[0m\n' "$1"; sleep 0.6; }
run() { prompt; type_out "$1"; eval "$1"; sleep 1; }
