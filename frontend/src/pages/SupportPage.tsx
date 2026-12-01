import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { PageHeader } from '../components/PageHeader';
import { CONTACT_EMAIL, SUPPORT_NAME } from '../data/contact';

const P = 'mb-4 text-[15px] leading-relaxed text-slate';
const H2 = 'mt-9 mb-2 font-serif text-[22px] font-semibold text-ink';
const LINK = 'font-semibold text-teal underline';

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <h2 className={H2}>{title}</h2>
      {children}
    </section>
  );
}

export function SupportPage() {
  return (
    <div className="mx-auto max-w-[820px]">
      <PageHeader eyebrow="Help" title="Support" description="Help with the website and the Flat Holm Gulls app" />

      <article className="rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)] md:p-8 [&>section:first-child>h2]:mt-0">
        <Section title="Contact us">
          <p className={P}>
            Your support contact is {SUPPORT_NAME}, for the Flat Holm Ringing Group. Write to{' '}
            <a href={`mailto:${CONTACT_EMAIL}`} className={LINK}>
              {CONTACT_EMAIL}
            </a>{' '}
            about a problem, a question or a sighting you have sent.
          </p>
        </Section>

        <Section title="Correct or delete a sighting">
          <p className={P}>
            Email us the ring code, the date and the place of the sighting, and say what should change. You can also ask
            us to delete your name, email address or photos.
          </p>
        </Section>

        <Section title="Stop email updates">
          <p className={P}>
            Every update we send about a gull has a link to change or stop those emails. If you can&apos;t find one, email
            us.
          </p>
        </Section>

        <Section title="A sighting in the app has not uploaded">
          <p className={P}>
            The app saves each sighting on your device and uploads it when there is a connection. Check that you are
            online and open the app. If the sighting is marked &quot;Needs attention&quot;, read the message shown with it
            and tap &quot;Edit&quot; to correct it. If you can&apos;t, email us.
          </p>
        </Section>

        <Section title="Your data">
          <p className={P}>
            The{' '}
            <Link to="/privacy" className={LINK}>
              privacy notice
            </Link>{' '}
            explains what we collect and how to ask us to change or delete it.
          </p>
        </Section>
      </article>
    </div>
  );
}
