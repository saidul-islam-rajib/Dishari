import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Button, Problems } from "@/shared/ui/basics.tsx";
import { Gallery, Help } from "@/shared/ui/layout.tsx";
import { Media } from "@/shared/ui/Media.tsx";
import { openPicture } from "./papers.ts";

interface NamedPicture {
  id: string;
  label: string;
}

export function OpenPictures({ name, pictures }: { name: string; pictures: NamedPicture[] }) {
  const { write } = useTexts();
  const [opened, setOpened] = useState<(NamedPicture & { blob: Blob })[]>();
  const [isBusy, setIsBusy] = useState(false);
  const [error, setError] = useState<unknown>();

  async function open() {
    setIsBusy(true);

    try {
      setOpened(
        await Promise.all(
          pictures.map(async (picture) => ({ ...picture, blob: await openPicture(picture.id) })),
        ),
      );
      setError(undefined);
    } catch (problem) {
      setError(problem);
    }

    setIsBusy(false);
  }

  if (opened) {
    return (
      <Gallery label={write("dashboard.paper_pictures", { name })}>
        {opened.map(({ id, label, blob }) => (
          <li key={id}>
            <Media
              blob={blob}
              isVideo={false}
              name={write("dashboard.paper_side_named", { name, side: label })}
            />
            <Help>{label}</Help>
          </li>
        ))}
      </Gallery>
    );
  }

  return (
    <>
      <Problems error={error} />
      <Button
        look="plain"
        icon="eye"
        isBusy={isBusy}
        aria-label={write("dashboard.paper_show_named", { name })}
        onClick={open}
      >
        {write("dashboard.paper_show")}
      </Button>
    </>
  );
}
