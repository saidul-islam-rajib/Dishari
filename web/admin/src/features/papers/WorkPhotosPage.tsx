import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { callIdentity } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Page, Problems, showDay } from "@/shared/ui/basics.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { vehicleIcon } from "@/shared/ui/icons.ts";
import { Actions, Badge, Card, Cards, Empty, Facts, type ShownFact } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { OpenPictures } from "./OpenPictures.tsx";
import {
  papersKey,
  usePaperNames,
  useWorkPhotos,
  type WorkPhoto,
  type WorkPhotoList,
  workPhotosPath,
} from "./papers.ts";
import { RefuseDialog } from "./RefuseDialog.tsx";

export function WorkPhotosPage() {
  const { write } = useTexts();
  const photos = useWorkPhotos();

  return (
    <Page title={write("dashboard.work_photos")} help={write("dashboard.work_photos_help")}>
      <Loaded query={photos}>
        {({ waiting, refusals }) =>
          waiting.length === 0 ? (
            <Empty>{write("dashboard.work_photos_none")}</Empty>
          ) : (
            <Cards>
              {waiting.map((photo) => (
                <PhotoCard key={photo.picture} photo={photo} refusals={refusals} />
              ))}
            </Cards>
          )
        }
      </Loaded>
    </Page>
  );
}

interface PhotoCardProps {
  photo: WorkPhoto;
  refusals: WorkPhotoList["refusals"];
}

function PhotoCard({ photo, refusals }: PhotoCardProps) {
  const { write } = useTexts();
  const { nameVehicle } = usePaperNames(undefined);
  const queries = useQueryClient();
  const [error, setError] = useState<unknown>();
  const [isBusy, setIsBusy] = useState(false);
  const [isRefusing, setIsRefusing] = useState(false);
  const { accountId, name, vehicle, needsHelmet, picture, facePicture, note, refusedInARow } = photo;
  const facts: ShownFact[] = [
    { title: "dashboard.papers_sent_at", value: <Moment at={photo.sentAt} /> },
    { title: "dashboard.work_until", value: showDay(photo.goodUntil, write) },
    { title: "dashboard.work_note", value: note },
  ];

  async function decide(decision: string, body: object) {
    try {
      await callIdentity("POST", `${workPhotosPath}/${decision}`, { accountId, picture, ...body });
    } finally {
      void queries.invalidateQueries({ queryKey: papersKey });
    }
  }

  async function accept() {
    setIsBusy(true);
    await decide("accept", {}).then(() => setError(undefined), setError);
    setIsBusy(false);
  }

  return (
    <Card title={name}>
      <Actions>
        {vehicle && (
          <>
            <Icon name={vehicleIcon(vehicle)} />
            <Badge>{nameVehicle(vehicle)}</Badge>
          </>
        )}
        <Badge tone="info" icon="shield-check">
          {write(needsHelmet ? "dashboard.work_look_helmet" : "dashboard.work_look_face")}
        </Badge>
        {refusedInARow > 0 && (
          <Badge tone="warn">{write("dashboard.work_refused_before", { count: refusedInARow })}</Badge>
        )}
      </Actions>
      <Facts facts={facts.filter(({ value }) => value)} />
      <OpenPictures
        name={name}
        pictures={[
          { id: picture, label: write("dashboard.work_new_photo") },
          ...(facePicture ? [{ id: facePicture, label: write("dashboard.work_face_photo") }] : []),
        ]}
      />
      <Problems error={error} />
      <Actions>
        <Button
          icon="check"
          isBusy={isBusy}
          aria-label={write("dashboard.paper_accept_named", { name })}
          onClick={accept}
        >
          {write("dashboard.paper_accept")}
        </Button>
        <Button
          look="plain"
          aria-label={write("dashboard.paper_refuse_named", { name })}
          onClick={() => setIsRefusing(true)}
        >
          {write("dashboard.paper_refuse")}
        </Button>
      </Actions>
      {isRefusing && (
        <RefuseDialog
          title={write("dashboard.paper_refuse_named", { name })}
          help="dashboard.work_refuse_help"
          refusals={refusals.filter(({ onlyWithHelmet }) => needsHelmet || !onlyWithHelmet)}
          send={(answer) => decide("refuse", answer)}
          onDone={() => setIsRefusing(false)}
        />
      )}
    </Card>
  );
}
