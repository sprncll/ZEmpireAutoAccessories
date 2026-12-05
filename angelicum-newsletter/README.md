# The Angelicum — Newsletter Website

Static website for **The Angelicum**, the student publication of the Higher
Education Department (HED), UST Angelicum College.

No build tools, no database, no server code. It's plain HTML, CSS and
JavaScript, so it runs on any free static host.

## How the content is organized

| Unit | Meaning |
| --- | --- |
| **Volume** | One academic year (e.g. Volume II = A.Y. 2026–2027) |
| **Issue** | Two per volume: Issue 1 (1st Semester) and Issue 2 (2nd Semester) |
| **Article** | A story inside an issue, labeled by section (News, Editorial, Opinion, Features, Campus Life, Sports, Literary) |

The **Issues** page shows each volume with two slots. An issue that isn't out
yet appears as "Coming soon".

## Pages

| File | What it shows |
| --- | --- |
| `index.html` | Front page: lead story, latest issue cover, the rest of the issue, social links, recent issues |
| `issues.html` | Archive of every volume and issue |
| `issue.html?v=2&i=1` | One issue: cover, summary, link to the print PDF, stories grouped by section |
| `article.html?id=...` | One article, with share buttons |
| `about.html` | About the publication + editorial board / staff box |
| `contact.html` | Email, submissions, corrections, social links |

## Editing content: only one file

**All content is in `assets/js/data.js`.** You don't need to touch any other file.

1. **Publication details and social links.** Edit `window.SITE` at the top.
   Paste your Facebook and Instagram page links (and TikTok, X or YouTube if you
   have them). A link left as `""` is hidden.
2. **Staff box.** Edit `window.STAFF`.
3. **New issue.** In `window.VOLUMES`, copy an existing issue block, change
   `issue`, `term`, `date`, `theme`, `summary`, and its `articles`.
4. **New academic year.** Copy a whole volume block, put it at the **top** of
   `VOLUMES`, and change `volume` and `ay`.

Article tips:
- Every article `id` must be unique: lowercase, with dashes (e.g. `v2i2-sports-finals`).
- `body` is a list of paragraphs. Start a paragraph with `## ` to make it a
  subheading, or `> ` to make it a pull quote.
- Optional `image: "assets/img/photo.jpg"` and `imageCaption: "..."` add a photo.
- Mark one article per issue with `featured: true` to make it the front-page lead.
- Issue covers: put the image in `assets/img/` and set `cover: "assets/img/vol2-issue1.jpg"`.
  Without one, a cover is drawn automatically.
- Print edition: set `pdf` to a PDF, Google Drive, Canva, or Issuu link.

**All the text in `data.js` now is SAMPLE placeholder text.** Replace it before
you announce the site.

Quick check: a stray or missing comma in `data.js` breaks the whole site
(it shows a blank page). If that happens, compare your edit with the block you
copied.

## Previewing on your computer

Open `index.html` in a browser by double-clicking it, or for a closer match to
the live site, run this in this folder:

```bash
python3 -m http.server 8000
```

Then go to http://localhost:8000.

## Putting it online (free)

Any of these work. Upload the contents of this folder:

- **GitHub Pages:** put this folder's contents in its own repository, then go to
  Settings → Pages → Deploy from branch. You get `https://<username>.github.io/<repo>/`.
- **Netlify** (netlify.com/drop): drag and drop this folder.
- **Cloudflare Pages:** connect the repository or upload the folder.

After it's live:
1. Set `siteUrl` in `data.js` to the live address so share links use it.
2. In every `.html` file, change `content="assets/img/share-card.png"` in the
   `og:image` line to the full address (e.g.
   `https://your-site/assets/img/share-card.png`). Facebook needs the full address
   to show the preview image.
3. Test a link at https://developers.facebook.com/tools/debug/ to check how it
   will look when posted.

## Connecting to social media

- Every page header and footer, the front page, each article, and the contact
  page link to your social pages, taken from `SITE.social`.
- Articles and issues have **Share** buttons (Facebook, X, email, copy link; on
  phones, copy link opens the phone's own share sheet).
- `assets/img/share-card.png` (1200×630) is the preview image shown when the
  site's link is posted. Replace it with your own design if you like, keeping
  the same size.
- On your Facebook and Instagram pages, put the website address in the bio or
  "Website" field. When you post a new issue, link straight to
  `issue.html?v=<volume>&i=<issue>`, and when you promote a story, link to its
  `article.html?id=...` address.

Note: link previews on Facebook show the site-wide title and image, not each
article's own title. That's a limit of keeping the site free of server code.
The post's caption carries the headline.

## Changing the look

Colors and fonts are the variables at the top of `assets/css/style.css`
(`--paper`, `--ink`, `--gold`, ...). Change them there and the whole site
follows.

To use the official seal or publication logo, add the image to `assets/img/`
and replace `assets/img/favicon.svg`. Use only logos the publication is
allowed to use.
