"""Exercise the API against a local Ollama protocol stub, without a model download."""

import json
import os
import socket
import subprocess
import threading
import time
import unittest
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
APP = ROOT / "src/AgentApi/bin/Debug/net8.0/AgentApi.dll"


class OllamaStub(BaseHTTPRequestHandler):
    models = []
    fail = False
    last_chat = None

    def log_message(self, *_):
        pass

    def reply(self, status, payload):
        data = json.dumps(payload).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if self.path != "/api/tags":
            self.reply(404, {"error": "not found"})
        elif self.fail:
            self.reply(503, {"error": "offline"})
        else:
            self.reply(200, {"models": [{"name": name, "model": name} for name in self.models]})

    def do_POST(self):
        data = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if self.path != "/api/chat":
            self.reply(404, {"error": "not found"})
        elif self.fail:
            self.reply(503, {"error": "offline"})
        else:
            type(self).last_chat = data
            self.reply(200, {
                "model": data["model"], "created_at": "2026-01-01T00:00:00Z",
                "message": {"role": "assistant", "content": "Stub response"},
                "done": True, "done_reason": "stop",
            })


def request(base, path, body=None, method=None):
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(base + path, data=data, method=method,
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=5) as response:
            return response.status, json.load(response)
    except urllib.error.HTTPError as error:
        return error.code, json.load(error)


class IntegrationTest(unittest.TestCase):
    def test_agent_lifecycle(self):
        server = ThreadingHTTPServer(("127.0.0.1", 0), OllamaStub)
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        base = f"http://127.0.0.1:{port}"
        env = os.environ.copy()
        env.update({
            "ASPNETCORE_URLS": base,
            "OllamaSettings__BaseUrl": f"http://127.0.0.1:{server.server_port}",
            "OllamaSettings__ModelName": "test-model",
            "OllamaSettings__Temperature": "0.3",
            "AgentSettings__Instructions": "Test system instruction.",
        })
        process = subprocess.Popen([os.environ.get("DOTNET_HOST", "dotnet"), str(APP)],
                                   cwd=ROOT / "src/AgentApi", env=env,
                                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            for _ in range(100):
                try:
                    code, _ = request(base, "/swagger/v1/swagger.json")
                    if code == 200:
                        break
                except urllib.error.URLError:
                    if process.poll() is not None:
                        self.fail("API exited during startup")
                    time.sleep(0.1)
            else:
                self.fail("API did not start")

            code, swagger = request(base, "/swagger/v1/swagger.json")
            self.assertEqual(len(swagger["paths"]), 3)
            self.assertIn("example", swagger["components"]["schemas"]["AgentChatResponse"])
            self.assertEqual(request(base, "/api/agents/chat", {"message": "hello"})[0], 409)
            self.assertEqual(request(base, "/api/agents/chat", {"message": "  "})[0], 400)
            code, health = request(base, "/api/agents/health")
            self.assertEqual((code, health["ollamaConnected"], health["modelAvailable"]), (503, True, False))
            self.assertEqual(request(base, "/api/agents/initialize", method="POST")[0], 503)

            OllamaStub.models = ["test-model:latest"]
            code, initialized = request(base, "/api/agents/initialize", method="POST")
            self.assertEqual((code, initialized["status"]), (200, "initialized"))
            self.assertEqual(request(base, "/api/agents/initialize", method="POST")[0], 200)
            code, health = request(base, "/api/agents/health")
            self.assertEqual((code, health["modelAvailable"], health["agentInitialized"]), (200, True, True))
            code, chat = request(base, "/api/agents/chat", {"message": "hello"})
            self.assertEqual((code, chat["response"], chat["modelName"]), (200, "Stub response", "test-model"))
            sent = OllamaStub.last_chat
            self.assertEqual(sent["options"]["temperature"], 0.3)
            self.assertTrue(any(m["role"] == "system" and m["content"] == "Test system instruction."
                                for m in sent["messages"]))
            self.assertTrue(any(m["role"] == "user" and m["content"] == "hello" for m in sent["messages"]))
            self.assertEqual(request(base, "/api/agents/chat", {"message": "second"})[0], 200)
            self.assertFalse(any(m["content"] == "hello" for m in OllamaStub.last_chat["messages"]))

            OllamaStub.fail = True
            self.assertEqual(request(base, "/api/agents/health")[0], 503)
            self.assertEqual(request(base, "/api/agents/chat", {"message": "hello"})[0], 503)
        finally:
            process.terminate()
            process.wait(timeout=10)
            server.shutdown()
            server.server_close()
            thread.join()
            OllamaStub.fail = False
            OllamaStub.models = []

    def test_invalid_configuration_prevents_startup(self):
        env = os.environ.copy()
        env["OllamaSettings__BaseUrl"] = "not-a-url"
        result = subprocess.run([os.environ.get("DOTNET_HOST", "dotnet"), str(APP)],
                                cwd=ROOT / "src/AgentApi", env=env,
                                capture_output=True, text=True, timeout=10)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("BaseUrl must be an absolute HTTP(S) URL", result.stderr)


if __name__ == "__main__":
    unittest.main()
