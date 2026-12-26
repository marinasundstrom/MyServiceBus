#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
project="$root/test/AotSmoke/MqttToRabbitMq"
work="$(mktemp -d)"
compose=(docker compose --project-name "msb-aot-multibus-$$" --file "$project/compose.yaml")
cleanup() {
  if [[ $? -ne 0 ]]; then "${compose[@]}" logs --tail 100 >&2; fi
  "${compose[@]}" down --volumes
  rm -rf "$work"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

dotnet publish "$project/MyServiceBus.MqttToRabbitMq.AotSmoke.csproj" \
  --configuration Release --use-current-runtime --output "$work/publish"
"${compose[@]}" up --detach --wait --wait-timeout 120
mqtt_address="$("${compose[@]}" port mqtt 1883)"
rabbit_address="$("${compose[@]}" port rabbit 5672)"
cd "$work"
./publish/MyServiceBus.MqttToRabbitMq.AotSmoke "${mqtt_address##*:}" "${rabbit_address##*:}"
