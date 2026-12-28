# VR Photography Studio

A virtual photo studio for photography students to practise lighting, camera angles and posing.
Runs on a laptop or desktop with a mouse and keyboard. No headset needed.

## Host the web version

The ready-made site is in [`WebBuild/`](WebBuild). Upload everything inside that folder
(`index.html` and `Build/`) to any static web server and open the address. No backend or database is needed.

- **HTTPS is recommended**, so browsers can cache the game files.
- **No compression headers are needed.** The files are gzip-compressed and unpacked by the page itself.
  Serve `.unityweb` files as they are (`application/octet-stream`), and do not add a `Content-Encoding` header.
- **It cannot be opened by double-clicking `index.html`.** To try it locally:

  ```
  cd WebBuild
  python3 -m http.server 8765
  ```

  Then open <http://localhost:8765>.
- **Size:** about 40 MB on the first visit.
- **Players need** the latest Chrome or Edge, a mouse and hardware acceleration. Phones and tablets are not supported.

## Build it again

1. Install Unity **6000.4.7f1** with **Web Build Support**.
2. Open this folder in Unity.
3. Choose **Tools > VR Photo Studio > Build Web Version**. The result replaces `WebBuild/`.

Keep the project on an NTFS or APFS drive. Builds fail on exFAT drives.
