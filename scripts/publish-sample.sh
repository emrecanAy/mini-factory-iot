#!/usr/bin/env bash
# Publishes one telemetry message to the local broker, as a device would.
# Usage: scripts/publish-sample.sh [temperature] [message-id]
# Needs only Docker: mosquitto_pub runs inside the broker container.
set -euo pipefail
cd "$(dirname "$0")/.."

temperature="${1:-78.4}"
message_id="${2:-$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)}"
timestamp="$(date -u +%Y-%m-%dT%H:%M:%SZ)"

payload=$(printf '{"messageId":"%s","machineId":"CONVEYOR-001","timestampUtc":"%s","temperatureCelsius":%s,"isRunning":true,"totalProduced":1250,"source":"manual-test"}' \
  "$message_id" "$timestamp" "$temperature")

echo "$payload" | docker compose -f infrastructure/docker-compose.yml exec -T mosquitto \
  mosquitto_pub -t factory/line-1/conveyor-001/telemetry -q 1 -s
echo "Published $message_id ($temperature °C)"
