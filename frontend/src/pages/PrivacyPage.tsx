import type { ReactNode } from 'react';
import { PageHeader } from '../components/PageHeader';

const CONTACT_EMAIL = 'flatholmgulls@gmail.com';
const LAST_UPDATED = '2 November 2026';

const P = 'mb-4 text-[15px] leading-relaxed text-slate';
const H2 = 'mt-9 mb-2 font-serif text-[22px] font-semibold text-ink';
const LIST = 'mb-4 list-disc pl-6 text-[15px] leading-relaxed text-slate';

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <h2 className={H2}>{title}</h2>
      {children}
    </section>
  );
}

export function PrivacyPage() {
  return (
    <div className="mx-auto max-w-[820px]">
      <PageHeader eyebrow="Your data" title="Privacy notice" description={`Last updated ${LAST_UPDATED}`} />

      <article className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)] md:p-8 [&>section:first-child>h2]:mt-0">
        <Section title="Who we are">
          <p className={P}>
            This website, flatholmgulls.com, is run by the Flat Holm Ringing Group, which decides what happens to the
            personal data described here. Write to us at{' '}
            <a href={`mailto:${CONTACT_EMAIL}`} className="font-semibold text-teal underline">
              {CONTACT_EMAIL}
            </a>{' '}
            for any question or request about your data.
          </p>
        </Section>

        <Section title="What we collect and why">
          <ul className={LIST}>
            <li>
              <strong className="text-ink">Sighting details.</strong> When you record a sighting we store the ring code,
              date, location (the pin you drop, plus the place name we look up for it), the bird&apos;s condition and any
              notes you write. This is the scientific record of where our birds travel, and we keep it as such.
            </li>
            <li>
              <strong className="text-ink">Name and email (optional).</strong> If you give them, we store them with your
              sighting so we can credit you and contact you about it. Please don&apos;t put personal information in the
              notes field.
            </li>
            <li>
              <strong className="text-ink">Email updates (optional).</strong> If you tick the box to be emailed about
              future sightings of a gull, we store your address against that bird and send you a message whenever someone
              else reports it. Every email has a link to change or stop them. We do this only because you asked us to.
            </li>
            <li>
              <strong className="text-ink">Photos (optional).</strong> See &quot;Photos&quot; below.
            </li>
            <li>
              <strong className="text-ink">Visits.</strong> When the site is opened we record your IP address, the country
              and city it maps to, the time, whether you used a mobile device, and whether you submitted a sighting, a
              photo or an email address during that visit. We do not store your browser&apos;s
              identification string. We use this to count visitors and see where they come from, and to help keep the site
              secure. Administrators can see these records, including the IP address.
            </li>
            <li>
              <strong className="text-ink">Administrator records.</strong> Changes made by site administrators are logged,
              and those logs can include the values that were changed.
            </li>
          </ul>
        </Section>

        <Section title="Photos">
          <p className={P}>
            Photos you upload are stored exactly as you send them. The public site shows resized copies with location data
            removed, but the original file can be opened by anyone who has its address, and it may still contain the GPS
            position and camera details your device embedded. If you do not want that shared, remove the location data from
            the photo before uploading it.
          </p>
        </Section>

        <Section title="Who receives your data">
          <p className={P}>We use these services to run the site. Some of them process data outside the UK.</p>
          <ul className={LIST}>
            <li>IONOS hosts our server, which is located in the UK.</li>
            <li>Resend sends our emails, from notifications@flatholmgulls.com.</li>
            <li>Google Maps turns the coordinates of a sighting into a place name.</li>
            <li>
              ip-api.com receives visitor IP addresses to work out the country and city. This lookup is sent over an
              unencrypted connection.
            </li>
            <li>
              OpenStreetMap (map tiles) and Google Fonts are loaded by your browser, so they see your IP address when a
              page loads.
            </li>
          </ul>
          <p className={P}>We do not use advertising or analytics services, and we do not sell personal data.</p>
        </Section>

        <Section title="How long we keep it">
          <ul className={LIST}>
            <li>
              Sightings are kept as part of the scientific record. If you ask us to remove your name and email, we delete
              them and keep the sighting itself without them.
            </li>
            <li>
              Email addresses for updates are kept until you unsubscribe or ask us to delete them.
            </li>
            <li>
              Visit records, including IP addresses, are not deleted automatically. We keep them until the data is deleted.
            </li>
            <li>Server log files are kept for up to 14 days.</li>
            <li>
              All data lives on our server. When that server is deleted, the data on it is deleted. We keep no separate
              backups.
            </li>
          </ul>
        </Section>

        <Section title="Storage in your browser">
          <p className={P}>
            We do not use cookies. When you record a sighting you can switch on &quot;Remember my name and email on this
            device&quot;. If you do, your name and email are saved in your browser&apos;s local storage so the form is
            filled in next time. Remembering them doesn&apos;t send them anywhere, and switching it off deletes them.
            Your browser also notes whether you have seen the guide to recording several gulls, so it is not shown
            again. Administrators&apos; browsers also store a login token.
          </p>
        </Section>

        <Section title="Your rights">
          <p className={P}>
            You can ask us for a copy of the data we hold about you, to correct it, or to delete it, and you can object to
            how we use it. Email us at{' '}
            <a href={`mailto:${CONTACT_EMAIL}`} className="font-semibold text-teal underline">
              {CONTACT_EMAIL}
            </a>
            . If you are not happy with our answer, you can complain to the Information Commissioner&apos;s Office
            (ico.org.uk).
          </p>
        </Section>

        <Section title="Changes">
          <p className={P}>If we change how we handle data, we will update this page and its date.</p>
        </Section>
      </article>
    </div>
  );
}
