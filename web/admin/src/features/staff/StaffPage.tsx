import { useState } from "react";
import { type Role, useRoles } from "@/features/roles/roles.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { call } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, type Column, Dialog, Moment, Notice, Page, Table } from "@/shared/ui/basics.tsx";
import { Checks, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions, Badge } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";

export interface StaffMember {
  accountId: string;
  name: string;
  number: string | null;
  state: "Invited" | "Active" | "Blocked";
  roles: string[];
  joinedAt: string;
  lastSignedInAt: string | null;
}

interface Invitation {
  token: string;
  endsAt: string;
}

type Work = { kind: "invite" } | { kind: "roles" | "reset" | "block"; person: StaffMember };

const staffKey = ["staff"];
const states: Record<StaffMember["state"], TextKey> = {
  Invited: "dashboard.state_invited",
  Active: "dashboard.state_active",
  Blocked: "dashboard.state_blocked",
};

const stateTones = { Invited: "info", Active: "good", Blocked: "bad" } as const;

export function StaffPage() {
  const { write } = useTexts();
  const canChange = useIsAllowed("staff.change");
  const canSeeRoles = useIsAllowed("roles.view");
  const canGive = useIsAllowed("roles.give") && canSeeRoles;
  const staff = usePaged<StaffMember>({
    queryKey: staffKey,
    path: "/admin/staff",
    from: "after",
    idOf: (person) => person.accountId,
  });
  const roles = useRoles(canSeeRoles);
  const [work, setWork] = useState<Work>();
  const [invitation, setInvitation] = useState<Invitation>();
  const close = () => setWork(undefined);
  const nameRole = (id: string) => roles.data?.roles.find((role) => role.id === id)?.name;

  function showInvitation(created: Invitation) {
    close();
    setInvitation(created);
  }

  const columns: Column<StaffMember>[] = [
    { title: "dashboard.name", show: (person) => person.name },
    { title: "dashboard.number", show: (person) => person.number },
    {
      title: "dashboard.state",
      show: (person) => <Badge tone={stateTones[person.state]}>{write(states[person.state])}</Badge>,
    },
    {
      title: "dashboard.last_sign_in",
      show: (person) =>
        person.lastSignedInAt ? <Moment at={person.lastSignedInAt} /> : write("dashboard.never"),
    },
  ];

  if (canSeeRoles) {
    columns.splice(3, 0, {
      title: "dashboard.roles",
      show: (person) => person.roles.map(nameRole).filter(Boolean).join(", "),
    });
  }

  if (canChange || canGive) {
    columns.push({
      title: "dashboard.actions",
      show: (person) => (
        <Actions>
          {canGive && person.state === "Active" && (
            <PersonButton
              person={person}
              text="dashboard.roles"
              label="dashboard.roles_named"
              onClick={() => setWork({ kind: "roles", person })}
            />
          )}
          {canChange && (
            <PersonButton
              person={person}
              text="dashboard.invite_again"
              label="dashboard.invite_again_named"
              onClick={() => setWork({ kind: "reset", person })}
            />
          )}
          {canChange && person.state !== "Blocked" && (
            <PersonButton
              person={person}
              text="dashboard.block"
              label="dashboard.block_named"
              onClick={() => setWork({ kind: "block", person })}
            />
          )}
        </Actions>
      ),
    });
  }

  return (
    <Page
      title={write("dashboard.staff")}
      help={write("dashboard.staff_help")}
      actions={
        canChange && (
          <Button icon="user-round-plus" onClick={() => setWork({ kind: "invite" })}>
            {write("dashboard.invite")}
          </Button>
        )
      }
    >
      <Paged query={staff}>
        {(rows) => (
          <Table
            label={write("dashboard.staff")}
            rows={rows}
            columns={columns}
            keyOf={(person) => person.accountId}
            empty="dashboard.no_staff"
          />
        )}
      </Paged>
      {work?.kind === "invite" && <Invite onDone={showInvitation} onClose={close} />}
      {work?.kind === "reset" && <Reset person={work.person} onDone={showInvitation} onClose={close} />}
      {work?.kind === "block" && <Block person={work.person} onClose={close} />}
      {work?.kind === "roles" && (
        <Dialog title={write("dashboard.roles_named", { target: work.person.name })} onClose={close}>
          <Loaded query={roles}>
            {(list) => <ChooseRoles person={work.person} roles={list.roles} onClose={close} />}
          </Loaded>
        </Dialog>
      )}
      {invitation && <ShowInvitation invitation={invitation} onClose={() => setInvitation(undefined)} />}
    </Page>
  );
}

interface PersonButtonProps {
  person: StaffMember;
  text: TextKey;
  label: TextKey;
  onClick: () => void;
}

function PersonButton({ person, text, label, onClick }: PersonButtonProps) {
  const { write } = useTexts();

  return (
    <Button look="plain" aria-label={write(label, { target: person.name })} onClick={onClick}>
      {write(text)}
    </Button>
  );
}

interface InviteProps {
  onDone: (invitation: Invitation) => void;
  onClose: () => void;
}

function Invite({ onDone, onClose }: InviteProps) {
  const { write } = useTexts();
  const change = useChange(staffKey);

  async function invite({ name, number, reason }: FormValues) {
    onDone(await change(() => call<Invitation>("POST", "/admin/staff", { name, number, reason })));
  }

  return (
    <Dialog title={write("dashboard.invite")} onClose={onClose}>
      <Form action="dashboard.invite" send={invite} onCancel={onClose}>
        <Field name="name" label={write("dashboard.name")} />
        <Field name="number" label={write("dashboard.number")} type="tel" />
        <ReasonField />
      </Form>
    </Dialog>
  );
}

function Reset({ person, onDone, onClose }: InviteProps & { person: StaffMember }) {
  const { write } = useTexts();
  const change = useChange(staffKey);

  async function reset({ reason }: FormValues) {
    onDone(
      await change(() =>
        call<Invitation>("POST", "/admin/staff/reset", { accountId: person.accountId, reason }),
      ),
    );
  }

  return (
    <Dialog title={write("dashboard.invite_again_named", { target: person.name })} onClose={onClose}>
      <p>{write("dashboard.invite_again_help")}</p>
      <Form action="dashboard.invite_again" send={reset} onCancel={onClose}>
        <ReasonField />
      </Form>
    </Dialog>
  );
}

function Block({ person, onClose }: { person: StaffMember; onClose: () => void }) {
  const { write } = useTexts();
  const change = useChange(staffKey);

  async function block({ reason }: FormValues) {
    await change(() => call("POST", "/admin/staff/block", { accountId: person.accountId, reason }));
    onClose();
  }

  return (
    <Dialog title={write("dashboard.block_named", { target: person.name })} onClose={onClose}>
      <p>{write("dashboard.block_help")}</p>
      <Form action="dashboard.block" send={block} onCancel={onClose} isDangerous>
        <ReasonField />
      </Form>
    </Dialog>
  );
}

interface ChooseRolesProps {
  person: StaffMember;
  roles: Role[];
  onClose: () => void;
}

function ChooseRoles({ person, roles, onClose }: ChooseRolesProps) {
  const { write } = useTexts();
  const change = useChange(staffKey, ["roles"], ["account", "permissions"]);
  const [held, setHeld] = useState(person.roles);

  async function save({ reason }: FormValues, data: FormData) {
    const wanted = data.getAll("roles").map(String);

    await change(async () => {
      for (const { id: roleId } of roles) {
        if (wanted.includes(roleId) !== held.includes(roleId)) {
          const isGiven = wanted.includes(roleId);
          await call("POST", `/admin/roles/${isGiven ? "give" : "take"}`, {
            roleId,
            accountId: person.accountId,
            reason,
          });
          setHeld((before) => (isGiven ? [...before, roleId] : before.filter((id) => id !== roleId)));
        }
      }
    });
    onClose();
  }

  return (
    <Form action="dashboard.save" send={save} onCancel={onClose}>
      <Checks
        name="roles"
        label={write("dashboard.roles")}
        choices={roles.map((role) => ({ value: role.id, label: role.name }))}
        chosen={person.roles}
      />
      <ReasonField />
    </Form>
  );
}

function ShowInvitation({ invitation, onClose }: { invitation: Invitation; onClose: () => void }) {
  const { write } = useTexts();
  const [isCopied, setIsCopied] = useState(false);
  const link = `${window.location.origin}/join#${invitation.token}`;

  async function copy() {
    await navigator.clipboard.writeText(link);
    setIsCopied(true);
  }

  return (
    <Dialog title={write("dashboard.invitation")} onClose={onClose}>
      <p>{write("dashboard.invitation_help")}</p>
      <p>
        <code>{link}</code>
      </p>
      <p>
        {write("dashboard.works_until")} <Moment at={invitation.endsAt} />
      </p>
      {isCopied && <Notice tone="good">{write("dashboard.copied")}</Notice>}
      <Actions>
        <Button onClick={copy}>{write("dashboard.copy")}</Button>
        <Button look="plain" onClick={onClose}>
          {write("dashboard.close")}
        </Button>
      </Actions>
    </Dialog>
  );
}
