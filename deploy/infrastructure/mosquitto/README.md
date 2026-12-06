# Mosquitto Broker Security Setup

Anonymous MQTT connections are disabled in `mosquitto.conf`. Before starting Docker Compose locally, generate the gitignored `passwd` file with your chosen credentials:

```bash
# 1. Create the backend service subscriber account (matches MQTT_USERNAME / MQTT_PASSWORD in .env)
docker run --rm -v "${PWD}/deploy/infrastructure/mosquitto:/mosquitto/config" \
  eclipse-mosquitto:2 mosquitto_passwd -b -c /mosquitto/config/passwd fleet-service "CHANGE_ME_STRONG_MQTT_PASSWORD"

# 2. (Optional) Add a per-tenant device publisher account whose username is the tenant GUID
docker run --rm -v "${PWD}/deploy/infrastructure/mosquitto:/mosquitto/config" \
  eclipse-mosquitto:2 mosquitto_passwd -b /mosquitto/config/passwd 11111111-1111-1111-1111-111111111111 "CHANGE_ME_DEVICE_PASSWORD"
```

For production deployments, uncomment the TLS `listener 8883` block in `mosquitto.conf`, mount your CA/server certificates into `/mosquitto/certs`, and set `MQTT_USE_TLS=true`.
