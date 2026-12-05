/* =====================================================================
   THE ANGELICUM — SITE CONTENT
   ---------------------------------------------------------------------
   This is the ONLY file you need to edit to publish a new issue.

   Structure:
     1 Academic Year (A.Y.) = 1 Volume
     1 Volume               = 2 Issues (usually 1st and 2nd Semester)

   To add a new issue: copy an issue block inside "issues: [ ... ]",
   change the numbers and text, and save. To start a new A.Y., copy a
   whole volume block and put it at the TOP of VOLUMES (newest first).

   Everything marked SAMPLE is placeholder text — replace it with your
   real articles before going live.
   ===================================================================== */

window.SITE = {
  name: "The Angelicum",
  school: "UST Angelicum College",
  department: "Higher Education Department",
  tagline: "The Official Student Publication of the Higher Education Department",
  motto: "Veritas in Caritate", // change or remove if your publication has its own motto
  email: "theangelicum.hed@example.com", // REPLACE with your official email
  location: "UST Angelicum College, Quezon City, Philippines",

  // Paste your page links here. Leave a link as "" to hide its icon.
  social: {
    facebook: "https://www.facebook.com/",   // e.g. https://www.facebook.com/TheAngelicumHED
    instagram: "https://www.instagram.com/", // e.g. https://www.instagram.com/theangelicum
    tiktok: "",
    x: "",
    youtube: ""
  },

  // The full web address once the site is online (used for share links).
  // Leave "" to use whatever address the page is opened from.
  siteUrl: "https://sprncll.github.io/the-angelicum/"
};

/* Sections used to label articles. Add or rename freely. */
window.SECTIONS = ["News", "Editorial", "Opinion", "Features", "Campus Life", "Sports", "Literary"];

/* The publication staff, shown on the About page. SAMPLE names. */
window.STAFF = {
  ay: "2026–2027",
  editorialBoard: [
    { role: "Editor-in-Chief", name: "Full Name" },
    { role: "Associate Editor", name: "Full Name" },
    { role: "Managing Editor", name: "Full Name" },
    { role: "News Editor", name: "Full Name" },
    { role: "Features Editor", name: "Full Name" },
    { role: "Literary Editor", name: "Full Name" },
    { role: "Sports Editor", name: "Full Name" },
    { role: "Layout & Graphics Head", name: "Full Name" },
    { role: "Social Media Manager", name: "Full Name" }
  ],
  staff: [
    { role: "Staff Writers", name: "Full Name, Full Name, Full Name" },
    { role: "Photojournalists", name: "Full Name, Full Name" },
    { role: "Cartoonists & Illustrators", name: "Full Name, Full Name" },
    { role: "Layout Artists", name: "Full Name, Full Name" }
  ],
  adviser: { role: "Publication Adviser", name: "Full Name" }
};

/* =====================================================================
   VOLUMES — newest first
   Each article needs a unique "id" (lowercase, dashes, no spaces).
   "body" is a list of paragraphs. A paragraph starting with "## " is
   shown as a subheading; one starting with "> " as a pull quote.
   "pdf" (optional) = link to the full print issue (PDF, Google Drive,
   Issuu, Canva, etc.). "cover" (optional) = image path, e.g.
   "assets/img/vol2-issue1.jpg". Without a cover a printed-style cover
   is drawn automatically.
   ===================================================================== */

window.VOLUMES = [
  {
    volume: 2,
    ay: "2026–2027",
    issues: [
      {
        issue: 1,
        term: "First Semester",
        date: "December 2026",
        theme: "Rooted, Rising", // SAMPLE issue theme
        cover: "",
        pdf: "",
        summary: "SAMPLE — Our first issue of the academic year looks at a semester of new beginnings: fresh faces on campus, renewed organizations, and the stories that shaped our first months back.",
        articles: [
          {
            id: "v2i1-welcome-new-academic-year",
            section: "News",
            title: "HED Opens A.Y. 2026–2027 with Mass of the Holy Spirit",
            author: "Staff Writer",
            date: "August 2026",
            featured: true,
            excerpt: "SAMPLE — Students, faculty, and staff gathered to formally open the academic year in prayer and thanksgiving.",
            body: [
              "SAMPLE ARTICLE — Replace this text with your real story. Students, faculty, and staff of the Higher Education Department gathered to formally open the new academic year with the traditional Mass of the Holy Spirit.",
              "Write your lead paragraph first: who, what, when, where, why, and how. Keep paragraphs short — they read better on phones, which is where most readers coming from social media will see this.",
              "## What's next",
              "Use subheadings like the one above to break up longer pieces.",
              "> \"A pull quote highlights one strong line from the story.\"",
              "Close with context, upcoming events, or a call to action for readers."
            ]
          },
          {
            id: "v2i1-editorial-voice",
            section: "Editorial",
            title: "Why a Student Press Still Matters",
            author: "The Editorial Board",
            date: "December 2026",
            excerpt: "SAMPLE — On moving from print to screen without losing what makes campus journalism worth reading.",
            body: [
              "SAMPLE EDITORIAL — Replace with the editorial board's position for this issue.",
              "An editorial speaks for the publication as a whole. State the issue, take a clear position, support it, and end with what the community should do."
            ]
          },
          {
            id: "v2i1-feature-org-fair",
            section: "Features",
            title: "Finding Your People: Inside the Org Fair",
            author: "Features Writer",
            date: "September 2026",
            excerpt: "SAMPLE — Booths, banners, and first conversations: a walk through the semester's organization fair.",
            body: [
              "SAMPLE FEATURE — Replace with your feature story.",
              "Features can be longer and more personal than news. Open with a scene or a person, then widen out to the bigger story."
            ]
          },
          {
            id: "v2i1-opinion-commute",
            section: "Opinion",
            title: "The Commute Is Part of the Curriculum",
            author: "Columnist",
            date: "October 2026",
            excerpt: "SAMPLE — A column on the hours students spend getting to class, and what they teach us.",
            body: ["SAMPLE OPINION COLUMN — Replace with your column. Opinions are the writer's own and are labelled so."]
          },
          {
            id: "v2i1-sports-intramurals",
            section: "Sports",
            title: "Intramurals Bring the Departments to the Court",
            author: "Sports Writer",
            date: "November 2026",
            excerpt: "SAMPLE — Results and highlights from this semester's intramurals.",
            body: ["SAMPLE SPORTS STORY — Replace with results, scores, and highlights."]
          },
          {
            id: "v2i1-literary-poem",
            section: "Literary",
            title: "Hallway at Dusk",
            author: "Contributor",
            date: "November 2026",
            excerpt: "SAMPLE — A poem.",
            body: [
              "SAMPLE POEM — Replace with a literary piece.",
              "Each line of a poem can be its own paragraph,",
              "so the layout keeps your line breaks."
            ]
          }
        ]
      }
      // Issue 2 of Volume 2 goes here when it is released (copy the block above).
    ]
  },
  {
    volume: 1,
    ay: "2025–2026",
    issues: [
      {
        issue: 2,
        term: "Second Semester",
        date: "May 2026",
        theme: "Closing Chapters",
        cover: "",
        pdf: "",
        summary: "SAMPLE — The second issue of our first volume: graduation, recognitions, and looking back on the year.",
        articles: [
          {
            id: "v1i2-graduation",
            section: "News",
            title: "Class of 2026 Marches On",
            author: "Staff Writer",
            date: "May 2026",
            excerpt: "SAMPLE — Graduates of the Higher Education Department receive their diplomas.",
            body: ["SAMPLE ARTICLE — Replace with your real story."]
          },
          {
            id: "v1i2-feature-farewell",
            section: "Features",
            title: "Letters to the Next Batch",
            author: "Features Writer",
            date: "May 2026",
            excerpt: "SAMPLE — Graduating students leave advice for those who come after them.",
            body: ["SAMPLE FEATURE — Replace with your real story."]
          }
        ]
      },
      {
        issue: 1,
        term: "First Semester",
        date: "December 2025",
        theme: "First Ink",
        cover: "",
        pdf: "",
        summary: "SAMPLE — The very first issue of The Angelicum: introducing the publication and its people.",
        articles: [
          {
            id: "v1i1-launch",
            section: "News",
            title: "The Angelicum Publishes Its First Issue",
            author: "Staff Writer",
            date: "December 2025",
            excerpt: "SAMPLE — The Higher Education Department's student publication releases its inaugural issue.",
            body: ["SAMPLE ARTICLE — Replace with your real story."]
          }
        ]
      }
    ]
  }
];
