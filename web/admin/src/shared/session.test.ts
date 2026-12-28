import { describe, expect, it, vi } from "vitest";
import { ApiError, addValues, explain, findProblems } from "@/shared/api.ts";
import { call, read, startSession } from "@/shared/session.ts";
import { texts, type Write } from "@/shared/texts.ts";
import { FakeServer, Refusal } from "@/testing/server.tsx";

const write: Write = (key, values) => texts.t(key, values as Record<string, string>);

describe("a call to the server", () => {
  it("renews an old token once for several calls", async () => {
    const server = new FakeServer();
    await startSession();
    server.on("GET /things", ({ signedAs }) =>
      signedAs === "Bearer token-2" ? ["thing"] : new Refusal(401, { code: "request.not_signed_in" }),
    );
    server.calls.length = 0;
    const before = server.sent("POST /connect/token").length;
    server.on("POST /connect/token", () => ({ access_token: "token-2" }));

    const answers = await Promise.all([read("/things"), read("/things"), read("/things")]);

    expect(answers).toEqual([["thing"], ["thing"], ["thing"]]);
    expect(server.sent("POST /connect/token")).toHaveLength(before + 1);
  });

  it("keeps the person signed in when renewing only failed to connect", async () => {
    const server = new FakeServer();
    await startSession();
    server
      .on("GET /things", () => new Refusal(401, { code: "request.not_signed_in" }))
      .on("POST /connect/token", () => new Refusal(503, { code: "request.service_off" }));

    await expect(read("/things")).rejects.toMatchObject({ status: 503 });
  });

  it("returns nothing for an empty answer", async () => {
    new FakeServer().on("POST /things", () => undefined);

    expect(await call("POST", "/things", {})).toBeUndefined();
  });

  it("explains a lost connection", async () => {
    vi.stubGlobal("fetch", () => Promise.reject(new TypeError("offline")));

    const error = await read("/things").catch((caught: unknown) => caught);

    expect(explain(findProblems(error)[0] ?? { code: "" }, write)).toMatch(/no connection/);
  });

  it.each([new Response("<html>", { status: 502 }), Response.json({ errors: [] }, { status: 500 })])(
    "explains an answer it can't read",
    async (response) => {
      new FakeServer().on("GET /things", () => response);

      const error = await read("/things").catch((caught: unknown) => caught);

      expect(findProblems(error)).toEqual([{ code: "request.unexpected" }]);
    },
  );
});

describe("problems", () => {
  it("with an unknown code get the general text", () => {
    expect(explain({ code: "brand.new" }, write)).toBe(write("request.unexpected"));
  });

  it("from our own code are not hidden as server answers", () => {
    expect(findProblems(new Error("bug"))).toEqual([{ code: "request.unexpected" }]);
    expect(new ApiError(400, [{ code: "a" }, { code: "b" }]).message).toBe("a, b");
  });
});

describe("an address", () => {
  it("holds only given values", () => {
    expect(addValues("/a", { one: "x y", two: "", three: null, four: undefined, five: 0 })).toBe(
      "/a?one=x+y&five=0",
    );
    expect(addValues("/a", {})).toBe("/a");
  });
});
