import { useMemo, useState } from "react";
import type { MapPlace, MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Dialog, Page, Table } from "@/shared/ui/basics.tsx";
import { Field, Form, ReasonField } from "@/shared/ui/form.tsx";
import { Actions, Fields } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type Landmark,
  type LandmarkDraft,
  landmarksKey,
  removeLandmark,
  saveLandmark,
  useLandmarks,
} from "./landmarks.ts";

const placeDecimals = 6;

const draftAt = (place?: MapPlace): LandmarkDraft => ({
  id: crypto.randomUUID(),
  name: "",
  latitude: place?.latitude.toFixed(placeDecimals) ?? "",
  longitude: place?.longitude.toFixed(placeDecimals) ?? "",
  version: 0,
});

const draftOf = (landmark: Landmark): LandmarkDraft => ({
  ...landmark,
  latitude: String(landmark.latitude),
  longitude: String(landmark.longitude),
});

export function LandmarksPage() {
  const { write } = useTexts();
  const landmarks = useLandmarks();
  const canChange = useIsAllowed("roads.change");
  const [draft, setDraft] = useState<LandmarkDraft>();

  return (
    <Page
      title={write("dashboard.landmarks")}
      help={write("dashboard.landmark_help")}
      actions={
        canChange && (
          <Button icon="plus" onClick={() => setDraft(draftAt())}>
            {write("dashboard.new_landmark")}
          </Button>
        )
      }
    >
      <Loaded query={landmarks}>
        {(list) => <KnownLandmarks list={list} canChange={canChange} onEdit={setDraft} />}
      </Loaded>
      {draft && <EditLandmark key={draft.id} draft={draft} onDone={() => setDraft(undefined)} />}
    </Page>
  );
}

interface KnownLandmarksProps {
  list: Landmark[];
  canChange: boolean;
  onEdit: (draft: LandmarkDraft) => void;
}

function KnownLandmarks({ list, canChange, onEdit }: KnownLandmarksProps) {
  const { write } = useTexts();
  const change = useChange(landmarksKey);
  const points = useMemo<MapPoint[]>(
    () =>
      list.map(({ id, name, latitude, longitude }) => ({
        id,
        title: name,
        latitude,
        longitude,
        look: "pin",
      })),
    [list],
  );
  const choose = (id: string) => {
    const found = list.find((landmark) => landmark.id === id);

    if (found) {
      onEdit(draftOf(found));
    }
  };
  const columns: Column<Landmark>[] = [
    { title: "dashboard.landmark", show: ({ name }) => name },
    { title: "dashboard.latitude", show: ({ latitude }) => latitude },
    { title: "dashboard.longitude", show: ({ longitude }) => longitude },
    {
      title: "dashboard.action",
      show: (landmark) =>
        canChange && (
          <Actions>
            <Button
              look="plain"
              aria-label={write("dashboard.change_named", { target: landmark.name })}
              onClick={() => onEdit(draftOf(landmark))}
            >
              {write("dashboard.change")}
            </Button>
            <ReasonButton
              text="dashboard.remove"
              title={write("dashboard.remove_named", { target: landmark.name })}
              isDangerous
              send={(reason) => change(() => removeLandmark(landmark, reason))}
            />
          </Actions>
        ),
    },
  ];

  return (
    <>
      <MapView
        points={points}
        {...(canChange && { onChoose: choose, onPlace: (place: MapPlace) => onEdit(draftAt(place)) })}
      />
      <Table
        label={write("dashboard.landmarks")}
        rows={list}
        columns={columns}
        keyOf={({ id }) => id}
        empty="dashboard.no_landmarks"
      />
    </>
  );
}

function EditLandmark({ draft, onDone }: { draft: LandmarkDraft; onDone: () => void }) {
  const { write } = useTexts();
  const change = useChange(landmarksKey);

  return (
    <Dialog
      title={
        draft.name ? write("dashboard.change_named", { target: draft.name }) : write("dashboard.new_landmark")
      }
      onClose={onDone}
    >
      <Form
        action="dashboard.save"
        onCancel={onDone}
        send={async (values) => {
          await change(() => saveLandmark(draft, values));
          onDone();
        }}
      >
        <Field name="name" label={write("dashboard.name")} value={draft.name} />
        <Fields>
          <Field name="latitude" type="number" label={write("dashboard.latitude")} value={draft.latitude} />
          <Field
            name="longitude"
            type="number"
            label={write("dashboard.longitude")}
            value={draft.longitude}
          />
        </Fields>
        <ReasonField />
      </Form>
    </Dialog>
  );
}
