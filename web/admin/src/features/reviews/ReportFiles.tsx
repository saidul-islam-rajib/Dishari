import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { callEvidence, readEvidenceFile } from "@/shared/session.ts";
import { hasText, type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded } from "@/shared/ui/basics.tsx";
import { Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Gallery, Help } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import type { ReportFile } from "./reviews.ts";

const hidePath = "/admin/uploads/hide";

export function ReportFiles({ files }: { files: ReportFile[] }) {
  const { write } = useTexts();

  if (files.length === 0) {
    return <Help>{write("dashboard.no_files")}</Help>;
  }

  return (
    <Gallery label={write("dashboard.files")}>
      {files.map((file, index) => (
        <li key={file.id}>
          <OneFile file={file} number={index + 1} />
        </li>
      ))}
    </Gallery>
  );
}

function explainFile({ hidden, refusal, state }: ReportFile): TextKey | undefined {
  if (hidden) {
    return "uploads.hidden";
  }

  if (state === "Checked") {
    return undefined;
  }

  if (refusal && hasText(refusal)) {
    return refusal;
  }

  return state === "Received" ? "uploads.not_checked" : "dashboard.file_missing";
}

function useFileName({ kind }: ReportFile, number: number) {
  const { write } = useTexts();
  return write(kind === "Video" ? "dashboard.video_number" : "dashboard.picture_number", { number });
}

function OneFile({ file, number }: { file: ReportFile; number: number }) {
  const { write } = useTexts();
  const [hidden, setHidden] = useState(file.hidden);
  const problem = explainFile({ ...file, hidden });
  const name = useFileName(file, number);

  async function showAgain(reason: string) {
    await callEvidence("POST", hidePath, { id: file.id, hidden: false, reason });
    setHidden(false);
  }

  return problem ? (
    <>
      <Help>{write(problem)}</Help>
      {hidden && file.state === "Checked" && (
        <ReasonButton
          text="dashboard.show_again"
          title={write("dashboard.show_file_again", { name })}
          send={showAgain}
        />
      )}
    </>
  ) : (
    <ShownFile file={file} number={number} onHidden={() => setHidden(true)} />
  );
}

function ShownFile({ file, number, onHidden }: { file: ReportFile; number: number; onHidden: () => void }) {
  const { write } = useTexts();
  const queries = useQueryClient();
  const [isHiding, setIsHiding] = useState(false);
  const queryKey = ["evidence", "file", file.id];
  const content = useQuery({
    queryKey,
    queryFn: () => readEvidenceFile(`/admin/uploads/${file.id}/file`),
    gcTime: 0,
    staleTime: Number.POSITIVE_INFINITY,
  });
  const isVideo = file.kind === "Video";
  const name = useFileName(file, number);

  async function hide({ reason }: FormValues) {
    await callEvidence("POST", hidePath, { id: file.id, hidden: true, reason });
    queries.removeQueries({ queryKey });
    onHidden();
  }

  return (
    <Loaded query={content}>
      {(blob) => (
        <>
          <Media blob={blob} isVideo={isVideo} name={name} />
          <Button look="plain" onClick={() => setIsHiding(true)}>
            {write("dashboard.hide_file", { name })}
          </Button>
          {isHiding && (
            <Dialog title={write("dashboard.hide_file", { name })} onClose={() => setIsHiding(false)}>
              <Form action="dashboard.hide" send={hide} isDangerous onCancel={() => setIsHiding(false)}>
                <p>{write("dashboard.hide_file_help")}</p>
                <ReasonField />
              </Form>
            </Dialog>
          )}
        </>
      )}
    </Loaded>
  );
}

function Media({ blob, isVideo, name }: { blob: Blob; isVideo: boolean; name: string }) {
  const [address, setAddress] = useState<string>();

  useEffect(() => {
    const created = URL.createObjectURL(blob);
    setAddress(created);
    return () => URL.revokeObjectURL(created);
  }, [blob]);

  if (!address) {
    return null;
  }

  return isVideo ? (
    <video src={address} aria-label={name} controls muted loop playsInline />
  ) : (
    <img src={address} alt={name} />
  );
}
