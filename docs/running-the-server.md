# Running the server

Everything runs in containers from [compose.yml](../deploy/compose.yml), on any computer with Docker. The hosting company is not chosen yet, so nothing here depends on one.

## Start

1. Build the images with `tools/images.sh`.
2. Create the secrets once, and keep the file outside the repository. Without it, stored personal data can't be read again.

   `PUBLIC_ADDRESS=https://… ALERT_ADDRESS=https://… deploy/new-secrets.sh > ~/platform-secrets.env`

3. Start with `deploy/platform.sh ~/platform-secrets.env up --detach --wait`.

The gateway and the charts answer only on this computer. Put a web server with https in front of the gateway. It must replace the `X-Forwarded-For` and `X-Forwarded-Proto` headers with the real address of the visitor, because the gateway counts requests by that address. Never open the gateway itself to the internet. If that is ever needed, set `BEHIND_PROXY=false` in the secrets file, so that nobody can invent an address. The accounts service refuses to start until a real SMS company is connected.

## Monitoring

| What | Alert |
| --- | --- |
| A service, the database, Kafka, Redis or the file storage stops for a minute | Urgent |
| A check gives no answer for three minutes | Urgent |
| A backup fails, or the last one is over a day old | Urgent |
| Someone reads too many records of people and is stopped | Urgent, within a minute |
| So many sign-in codes are asked for in an hour that no more are sent | Urgent, within a minute |
| A team member opens unusually many pictures and is stopped | Urgent, within a minute |
| More than 5 of 100 requests fail for two minutes | Urgent |
| The room for pictures and videos is used up, so uploads are paused | Urgent |
| The room for pictures and videos is over 80 percent full | Soon |
| Pictures or videos are still there an hour after they should be deleted | Urgent |
| Pictures or videos wait over half an hour for their check | Soon |
| A picture or video is locked, because it may be indecent | Urgent |
| One in twenty answers takes over two seconds for ten minutes | Soon |

Alerts go to `ALERT_ADDRESS` as a web request, once when they start and once when they end. A blip under a minute sends nothing. The rules are in [alerts.yml](../deploy/monitoring/alerts.yml), and the receivers in [alerting.yml](../deploy/monitoring/alerting.yml). The charts are at `127.0.0.1:3000`, with the user `admin` and `CHARTS_PASSWORD` from the secrets file.

These alerts run beside the server. If the whole computer stops, they stop too, so an outside check of the public address is also needed at launch (REQ-146).

## Database connections

The database accepts 250 connections, and each copy of a service keeps at most 40 and two more for its settings, so the backup and the health check always find a free one. When more copies run, raise `DATABASE_LIMIT` or lower `DATABASE_CONNECTIONS` in the secrets file.

Each service has its own database, and its own name and password for it, so one service can't read what another keeps. `create-roles.sh` makes them when the database starts for the first time. To add a service later, add its name to `DATABASE_SERVICES` and its password to the secrets file, then run:

`deploy/platform.sh ~/platform-secrets.env up --detach database`, and after it
`deploy/platform.sh ~/platform-secrets.env exec database /docker-entrypoint-initdb.d/zz-create-roles.sh`

## What each program can reach

| Network | Who is on it | Way to the internet |
| --- | --- | --- |
| entry | Gateway, dashboard, the services behind the gateway | Yes |
| databases | The database, the services with data, the backup | No |
| messages | Kafka and the services | No |
| counters | Redis and the gateway | No |
| files | The file storage and the evidence service | No |
| pictures | The vision service, Kafka, the file storage | No |
| measures, reports, watch | Monitoring | Only watch, for the alerts |

Programs run without any right over the computer, and most can't change their own files. `PROGRAM_LIMIT` is the most processes and threads one of them may have. Limits on memory are chosen with the computer at launch.

## Files

Pictures and videos are in the file storage, which no address outside the server can reach. It has three places: new files, checked files and locked files. The contents are encrypted, but the keys are in the list of files on the same disk, so encrypt the whole disk as well. The service may put a file into the locked place, but no part of the system can open it there.

The vision service checks each new file and writes the checked copy. It opens files in a separate process without any key or network, with limits on time and memory, so a harmful file can't reach more. When it is off, new files wait and nothing is lost.

A file that may be indecent goes to the locked place, where no service and no role can read it. It is never deleted by the app, not even with the account. Before launch the owner agrees with a lawyer what happens next, and who may open the storage itself for it.

Files leave by themselves. The settings under `files.` say how long an unfinished upload, a first copy, a picture and a video stay. A picture that proves a hole on the map stays as long as the hole. If files stay after their time, an urgent alert comes after an hour.

Set `STORAGE_FOLDER` in the secrets file to a folder on the large disk. The daily backup covers the databases, not the files, so copy that folder to another place too.

## Backup

Every day at 19:30 UTC, 01:30 in Dhaka, the backup writes an encrypted copy of each database, restores it into a temporary database as a test, and only then keeps it. Copies stay for 30 days. `BACKUP_TIME`, `BACKUP_DAYS` and `BACKUP_FOLDER` in the secrets file change this. A failed backup is tried again every ten minutes (REQ-145).

| Task | Command |
| --- | --- |
| Copy now | `deploy/platform.sh ~/platform-secrets.env exec backup /opt/backup/backup.sh accounts` |
| Restore the newest copy | `deploy/platform.sh ~/platform-secrets.env exec backup /opt/backup/restore.sh accounts restored` |
| Restore another copy | Add its file name at the end of the command above |

A restore never writes over data. It needs a new or empty database, a sealed copy that nobody changed, and the same `BACKUP_KEY`. To use the restored data, stop the service, rename the databases, and start the service again.

Set `BACKUP_FOLDER` to a folder on another disk, and copy that folder to another place each day. Keep the secrets file in a third place. Without it, neither the copies nor the personal data in them can be read.
