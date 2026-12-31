import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { call } from "@/shared/session.ts";
import { hasText, useTexts, type Write } from "@/shared/texts.ts";
import { Button, type Column, Dialog, Page, Table } from "@/shared/ui/basics.tsx";
import { Checks, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Actions } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type Role, rolesKey, useRoles } from "./roles.ts";

type Work = { kind: "create" } | { kind: "change" | "delete"; role: Role };

const namePermission = (permission: string, write: Write) => {
  const key = `permission.${permission}`;
  return hasText(key) ? write(key) : permission;
};

export function RolesPage() {
  const { write } = useTexts();
  const roles = useRoles();
  const canChange = useIsAllowed("roles.change");
  const [work, setWork] = useState<Work>();
  const close = () => setWork(undefined);
  const columns: Column<Role>[] = [
    { title: "dashboard.name", show: (role) => role.name },
    { title: "dashboard.people", show: (role) => role.people },
    {
      title: "dashboard.permissions",
      show: (role) =>
        role.isOwner
          ? write("dashboard.every_permission")
          : role.permissions.map((permission) => namePermission(permission, write)).join(", "),
    },
  ];

  if (canChange) {
    columns.push({
      title: "dashboard.actions",
      show: (role) =>
        !role.isOwner && (
          <Actions>
            <Button
              look="plain"
              aria-label={write("dashboard.change_named", { target: role.name })}
              onClick={() => setWork({ kind: "change", role })}
            >
              {write("dashboard.change")}
            </Button>
            <Button
              look="plain"
              aria-label={write("dashboard.delete_named", { target: role.name })}
              onClick={() => setWork({ kind: "delete", role })}
            >
              {write("dashboard.delete")}
            </Button>
          </Actions>
        ),
    });
  }

  return (
    <Page
      title={write("dashboard.roles")}
      help={write("dashboard.roles_help")}
      actions={
        canChange && (
          <Button icon="plus" onClick={() => setWork({ kind: "create" })}>
            {write("dashboard.new_role")}
          </Button>
        )
      }
    >
      <Loaded query={roles}>
        {(list) => (
          <>
            <Table
              label={write("dashboard.roles")}
              rows={list.roles}
              columns={columns}
              keyOf={(role) => role.id}
              empty="dashboard.no_roles"
            />
            {work?.kind === "delete" && <DeleteRole role={work.role} onDone={close} />}
            {work && work.kind !== "delete" && (
              <EditRole
                role={work.kind === "change" ? work.role : undefined}
                permissions={list.permissions}
                onDone={close}
              />
            )}
          </>
        )}
      </Loaded>
    </Page>
  );
}

interface EditRoleProps {
  role: Role | undefined;
  permissions: string[];
  onDone: () => void;
}

function EditRole({ role, permissions, onDone }: EditRoleProps) {
  const { write } = useTexts();
  const change = useChange(rolesKey, ["account", "permissions"]);

  async function save({ name, reason }: FormValues, data: FormData) {
    const details = { name, reason, permissions: data.getAll("permissions") };
    await change(() =>
      role
        ? call("PUT", "/admin/roles", { ...details, roleId: role.id, version: role.version })
        : call("POST", "/admin/roles", details),
    );
    onDone();
  }

  return (
    <Dialog
      title={role ? write("dashboard.change_named", { target: role.name }) : write("dashboard.new_role")}
      onClose={onDone}
    >
      <Form action="dashboard.save" send={save} onCancel={onDone}>
        <Field name="name" label={write("dashboard.name")} value={role?.name} />
        <Checks
          name="permissions"
          label={write("dashboard.permissions")}
          choices={permissions.map((value) => ({ value, label: namePermission(value, write) }))}
          chosen={role?.permissions ?? []}
        />
        <ReasonField />
      </Form>
    </Dialog>
  );
}

function DeleteRole({ role, onDone }: { role: Role; onDone: () => void }) {
  const { write } = useTexts();
  const change = useChange(rolesKey, ["staff"], ["account", "permissions"]);

  async function remove({ reason }: FormValues, data: FormData) {
    await change(() =>
      call("POST", "/admin/roles/delete", {
        roleId: role.id,
        removeFromPeople: data.has("removeFromPeople"),
        reason,
      }),
    );
    onDone();
  }

  return (
    <Dialog title={write("dashboard.delete_named", { target: role.name })} onClose={onDone}>
      <Form action="dashboard.delete" send={remove} onCancel={onDone} isDangerous>
        {role.people > 0 && (
          <Checks
            name="removeFromPeople"
            label={write("dashboard.role_in_use", { people: role.people })}
            choices={[{ value: "yes", label: write("dashboard.remove_from_people") }]}
          />
        )}
        <ReasonField />
      </Form>
    </Dialog>
  );
}
