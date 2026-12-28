import type { MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";

const noPoints: MapPoint[] = [];

export function MapPage() {
  const { write } = useTexts();

  return (
    <Page title={write("dashboard.map")}>
      <MapView points={noPoints} />
    </Page>
  );
}
