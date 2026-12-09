source "$(dirname "$0")/term-lib.sh"
comment "Subscribe to every topic under factory/ and print the next 4 messages (the simulator is running)"
run "docker compose -f infrastructure/docker-compose.yml exec -T mosquitto mosquitto_sub -t 'factory/#' -v -C 4"
sleep 1
