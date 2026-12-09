source "$(dirname "$0")/term-lib.sh"
id="demo-dup-$(date +%H%M%S)"
comment "Publish one reading, then the same messageId again (what a QoS 1 retry looks like)"
run "scripts/publish-sample.sh 79.2 $id"
run "scripts/publish-sample.sh 79.2 $id"
sleep 1
comment "The API log: the second copy was skipped"
run "grep -h '$id' /tmp/api.log | sed 's/^ *//'"
comment "How many rows does the database hold for it?"
run "curl -s 'http://localhost:5080/api/machines/CONVEYOR-001/telemetry?take=50' | jq '[.[] | select(.messageId == \"$id\")] | length'"
sleep 1
