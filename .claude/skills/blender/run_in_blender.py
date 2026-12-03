"""Run a Python file inside the open Blender, through the official Blender MCP add-on."""
import json
import socket
import sys

HOST, PORT = "127.0.0.1", 9876


def main() -> int:
    if len(sys.argv) not in (2, 3):
        print("usage: run_in_blender.py <file.py> [timeout_s]", file=sys.stderr)
        return 2
    with open(sys.argv[1], encoding="utf-8-sig") as code_file:
        code = code_file.read()
    timeout_s = float(sys.argv[2]) if len(sys.argv) == 3 else 60.0
    request = json.dumps({"type": "execute", "code": code, "strict_json": False}) + "\0"

    reply = b""
    try:
        with socket.create_connection((HOST, PORT), timeout=5) as connection:
            connection.settimeout(timeout_s)
            connection.sendall(request.encode("utf-8"))
            while b"\0" not in reply:
                chunk = connection.recv(65536)
                if not chunk:
                    print("Blender closed the connection before replying", file=sys.stderr)
                    return 1
                reply += chunk
    except OSError as error:
        print(f"Blender at {HOST}:{PORT}: {error}", file=sys.stderr)
        return 1

    response = json.loads(reply.split(b"\0", 1)[0])
    print(json.dumps(response, indent=2))
    return 0 if response.get("status") == "ok" else 1


if __name__ == "__main__":
    sys.exit(main())
