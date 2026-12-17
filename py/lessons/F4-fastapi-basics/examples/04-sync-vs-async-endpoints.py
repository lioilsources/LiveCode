# Example 04 — `def` vs `async def`: kde tvůj handler běží a co se stane, když
# v něm zavoláš něco blokujícího.
#
#   uv run python lessons/F4-fastapi-basics/examples/04-sync-vs-async-endpoints.py
#
# `async def` běží přímo na event loopu (jedno vlákno pro všechny requesty).
# `def` pustí FastAPI do thread poolu (anyio, 40 vláken). Blokující volání
# (`time.sleep`, sync DB driver, `requests`) proto v `async def` zastaví VŠECHNO.
#
# Měří se přes httpx2.AsyncClient + ASGITransport: klient i appka sdílí jeden
# event loop, stejně jako requesty pod uvicornem. (TestClient bez `with` dá
# každému volání vlastní loop, takže by tu past schoval.)
import asyncio
import threading
import time

import httpx2
from fastapi import FastAPI

DELAY = 0.2  # jedna "pomalá operace"

app = FastAPI()


@app.get("/async-blocking")
async def async_blocking() -> dict[str, str]:
    time.sleep(DELAY)  # noqa: ASYNC251 🧨 blokuje event loop; přesně tohle ruff hlídá
    return {"thread": threading.current_thread().name}


@app.get("/sync-blocking")
def sync_blocking() -> dict[str, str]:
    time.sleep(DELAY)  # v pořádku: běží ve worker vlákně, loop je volný
    return {"thread": threading.current_thread().name}


@app.get("/async-await")
async def async_await() -> dict[str, str]:
    await asyncio.sleep(DELAY)  # neblokující čekání: loop mezitím obsluhuje ostatní
    return {"thread": threading.current_thread().name}


@app.get("/async-to-thread")
async def async_to_thread() -> dict[str, str]:
    await asyncio.to_thread(time.sleep, DELAY)  # blokující kód odsunutý do vlákna
    return {"thread": threading.current_thread().name}


@app.get("/ping")
async def ping() -> dict[str, bool]:
    return {"pong": True}


async def burst(client: httpx2.AsyncClient, path: str, count: int) -> None:
    started = time.perf_counter()
    responses = await asyncio.gather(*(client.get(path) for _ in range(count)))
    elapsed = time.perf_counter() - started
    threads = sorted({res.json()["thread"] for res in responses})
    print(f"{count:3}× {path:17} → {elapsed:4.2f} s   handler běžel v: {', '.join(threads)}")


async def ping_while_busy(client: httpx2.AsyncClient, path: str) -> None:
    # 5 pomalých requestů a 50 ms po nich nevinný /ping: kdy dostane odpověď?
    started = time.perf_counter()
    slow = [asyncio.create_task(client.get(path)) for _ in range(5)]
    await asyncio.sleep(0.05)
    await client.get("/ping")
    print(f"/ping vedle 5× {path:15} → odpověď v čase {time.perf_counter() - started:4.2f} s")
    await asyncio.gather(*slow)


async def main() -> None:
    transport = httpx2.ASGITransport(app=app)
    async with httpx2.AsyncClient(transport=transport, base_url="http://test") as client:
        await client.get("/ping")  # zahřátí: první request staví middleware stack

        print(f"### 5 souběžných requestů, každý {DELAY} s práce")
        for path in ["/async-blocking", "/sync-blocking", "/async-await", "/async-to-thread"]:
            await burst(client, path, 5)

        print("\n### co vidí ostatní klienti")
        await ping_while_busy(client, "/async-blocking")
        await ping_while_busy(client, "/sync-blocking")

        print("\n### thread pool není nekonečný: 80 requestů na 40 vláken = 2 vlny")
        await burst(client, "/sync-blocking", 80)
        await burst(client, "/async-await", 80)


if __name__ == "__main__":
    asyncio.run(main())


# Výstup: (časy z jednoho běhu; liší se o setiny, poměry zůstávají)
#
# ### 5 souběžných requestů, každý 0.2 s práce
#   5× /async-blocking   → 1.05 s   handler běžel v: MainThread
#   5× /sync-blocking    → 0.22 s   handler běžel v: AnyIO worker thread
#   5× /async-await      → 0.20 s   handler běžel v: MainThread
#   5× /async-to-thread  → 0.21 s   handler běžel v: MainThread
#
# ### co vidí ostatní klienti
# /ping vedle 5× /async-blocking → odpověď v čase 1.04 s
# /ping vedle 5× /sync-blocking  → odpověď v čase 0.05 s
#
# ### thread pool není nekonečný: 80 requestů na 40 vláken = 2 vlny
#  80× /sync-blocking    → 0.43 s   handler běžel v: AnyIO worker thread
#  80× /async-await      → 0.21 s   handler běžel v: MainThread
