# Running the server

Everything runs in containers from [compose.yml](../deploy/compose.yml), on any computer with Docker. The hosting company is not chosen yet, so nothing here depends on one.

## Start

1. Build the images with `tools/images.sh`.
2. Create the secrets once, and keep the file outside the repository. Without it, stored personal data can't be read again.

   `PUBLIC_ADDRESS=https://… ALERT_ADDRESS=https://… deploy/new-secrets.sh > ~/platform-secrets.env`

3. Start with `deploy/platform.sh ~/platform-secrets.env up --detach --wait`.

The gateway and the charts answer only on this computer. Put a web server with https in front of the gateway. The accounts service refuses to start until a real SMS company is connected.

## Monitoring

| What | Alert |
| --- | --- |
| A service, the database, Kafka or Redis stops for a minute | Urgent |
| A check gives no answer for three minutes | Urgent |
| More than 5 of 100 requests fail for two minutes | Urgent |
| One in twenty answers takes over two seconds for ten minutes | Soon |

Alerts go to `ALERT_ADDRESS` as a web request, once when they start and once when they end. A blip under a minute sends nothing. The rules are in [alerts.yml](../deploy/monitoring/alerts.yml), and the receivers in [alerting.yml](../deploy/monitoring/alerting.yml). The charts are at `127.0.0.1:3000`, with the user `admin` and `CHARTS_PASSWORD` from the secrets file.

These alerts run beside the server. If the whole computer stops, they stop too, so an outside check of the public address is also needed at launch (REQ-146).
