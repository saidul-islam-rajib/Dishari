import { useEffect, useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Notice } from "@/shared/ui/basics.tsx";
import { bell } from "@/shared/ui/bell.ts";
import { Actions, ButtonLink } from "@/shared/ui/layout.tsx";
import { answerAlerts, isWaiting, useAlerts, useDuty } from "./alerts.ts";

export function AlertBell() {
  return useIsAllowed(answerAlerts) && <Watch />;
}

function Watch() {
  const { write } = useTexts();
  const alerts = useAlerts();
  const duty = useDuty();
  const [isSilent, setIsSilent] = useState(false);
  const waiting = alerts.data?.filter(isWaiting) ?? [];
  const isOnDuty = Boolean(duty.data?.until);
  const mustRing = isOnDuty && waiting.length > 0;
  const readAt = alerts.dataUpdatedAt;

  useEffect(() => {
    if (readAt > 0 && isOnDuty) {
      setIsSilent(mustRing ? !bell.ring() : !bell.isReady);
    }
  }, [readAt, mustRing, isOnDuty]);

  return (
    <>
      {(alerts.isError || duty.isError) && <Notice tone="bad">{write("dashboard.alerts_not_read")}</Notice>}
      {isOnDuty && isSilent && (
        <Notice tone="warn">
          <p>{write("dashboard.sound_is_off")}</p>
          <Actions>
            <Button icon="bell" onClick={async () => setIsSilent(!(await bell.prepare()))}>
              {write("dashboard.turn_on_sound")}
            </Button>
          </Actions>
        </Notice>
      )}
      {waiting.length > 0 && (
        <Notice tone="bad">
          <p>{write("dashboard.alerts_wait", { count: waiting.length })}</p>
          <Actions>
            <ButtonLink to="/alerts">{write("dashboard.open_alerts")}</ButtonLink>
          </Actions>
        </Notice>
      )}
    </>
  );
}
