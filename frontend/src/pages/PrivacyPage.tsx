import type { ReactNode } from 'react';
import { PageHeader } from '../components/PageHeader';
import { CONTACT_EMAIL } from '../data/contact';

const LAST_UPDATED = '31 December 2026';
const RESEND_DPA_URL = 'https://resend.com/legal/dpa';
const GOOGLE_PRIVACY_URL = 'https://policies.google.com/privacy';
const GOOGLE_FONTS_PRIVACY_URL = 'https://fonts.google.com/faq#privacy';
const IP_API_PRIVACY_URL = 'https://ip-api.com/docs/legal';
const OSM_PRIVACY_URL = 'https://osmfoundation.org/wiki/Privacy_Policy';
const APPLE_MAPS_PRIVACY_URL = 'https://www.apple.com/legal/privacy/data/en/apple-maps/';

const P = 'mb-4 text-[15px] leading-relaxed text-slate';
const H2 = 'mt-9 mb-2 font-serif text-[22px] font-semibold text-ink';
const LIST = 'mb-4 list-disc pl-6 text-[15px] leading-relaxed text-slate';
const LINK = 'font-semibold text-teal underline';

function ExternalLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a href={href} className={LINK} target="_blank" rel="noreferrer">
      {children}
    </a>
  );
}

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
            This notice covers the website and the Flat Holm Gulls app. The website, flatholmgulls.com, is run by the
            Flat Holm Ringing Group, and the app is published on its behalf. The group decides what happens to the
            personal data described here. Write to us at{' '}
            <a href={`mailto:${CONTACT_EMAIL}`} className={LINK}>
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
              <strong className="text-ink">Accounts (optional).</strong> You can create an account on the website. We
              store your first name, surname and email, when you registered and last signed in, and which sightings you
              sent while signed in. Your password is stored only in a scrambled form that cannot be read back. We can
              block an account from signing in; we then note when, and why. You do not need an account to record a
              sighting.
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
              <strong className="text-ink">Visits.</strong> When the website is opened, or when you send a sighting from
              the app, we record your IP address, the country and city it maps to, the time, and whether you submitted a
              sighting, a photo or an email address during that visit. We also record whether you used a mobile device,
              and sightings sent from the app count as sent from one. We do not store your browser&apos;s identification
              string. We use this to count visitors, see where they come from and keep the service secure, including for
              sightings sent from the app. Administrators can see these records, including the IP address.
            </li>
            <li>
              <strong className="text-ink">Administrator records.</strong> Changes made by site administrators are logged,
              and those logs can include the values that were changed.
            </li>
          </ul>
        </Section>

        <Section title="Photos">
          <p className={P}>Photos sent with a sighting are public, whether they come from the website or the app.</p>
          <p className={P}>
            Photos appear on the website and in the app straight away, before anyone has checked them. An administrator
            can hide or delete any photo at any time.
          </p>
          <p className={P}>
            Anyone can report a photo from the app, or email us about it. A report from the app does not store who sent
            it: we keep only how many times the photo was reported and when it last was, and we let the administrators know by email.
            Your request is still recorded in our server logs like any other visit. A photo that has been hidden or deleted may
            stay visible for up to a year in browser, app or proxy caches that already hold a copy.
          </p>
          <p className={P}>
            Photos you upload on the website are stored exactly as you send them. The public site shows resized copies with
            location data removed, but the original file can be opened by anyone who has its address, and it may still
            contain the GPS position and camera details your device embedded. If you do not want that shared, remove the
            location data from the photo before uploading it.
          </p>
        </Section>

        <Section title="The app">
          <p className={P}>
            The app sends the same sighting details as the website. This is how it uses your device.
          </p>
          <ul className={LIST}>
            <li>
              <strong className="text-ink">Location.</strong> The app reads your location only when you tap to use your
              current position. You can drop a pin on the map instead. The location on the form is sent with your
              sighting.
            </li>
            <li>
              <strong className="text-ink">Camera and photos.</strong> The app uses the camera only when you choose to
              take a photo, and does not add that photo to your library. From your library, it receives only the photos
              you pick.
            </li>
            <li>
              <strong className="text-ink">Photo date and position.</strong> The app reads these on your device to fill in
              the form: the date comes from the first photo you add, and the position is used if you have not chosen a
              location. Before uploading, the app removes the photo&apos;s metadata (EXIF), including its GPS position.
            </li>
            <li>
              <strong className="text-ink">Offline queue and history.</strong> Sightings waiting to be sent are saved on
              your device, with their photos, until our server accepts them. The app then deletes its copies of the
              photos, but the sighting, including any name, email, location and notes, stays in the app&apos;s history
              until you remove it. This data may be included in your device backups.
            </li>
            <li>
              <strong className="text-ink">Remembered details.</strong> If you switch on &quot;Remember my name and email
              on this device&quot;, they are saved in the iOS Keychain on your device when you save a sighting.
              Switching it off in the app deletes them straight away. Remembering them doesn&apos;t send them anywhere.
            </li>
          </ul>
        </Section>

        <Section title="Who receives your data">
          <p className={P}>
            We use these services to run the website and the app. Some of them process data outside the UK.
          </p>
          <ul className={LIST}>
            <li>IONOS hosts our server, which is located in the UK.</li>
            <li>
              Resend sends our emails, from notifications@flatholmgulls.com. It receives the email addresses we write to
              and the content of those emails, under its <ExternalLink href={RESEND_DPA_URL}>data processing agreement</ExternalLink>,
              which includes the UK Extension to the EU-US Data Privacy Framework.
            </li>
            <li>
              Google Maps turns coordinates into a place name. Our server sends it only the coordinates of a sighting.
              Google handles them under the <ExternalLink href={GOOGLE_PRIVACY_URL}>Google Privacy Policy</ExternalLink>.
            </li>
            <li>
              ip-api.com works out the country and city from IP addresses. It receives them from visitors to the website
              and from people who send sightings from the app. This lookup is not encrypted. The service{' '}
              <ExternalLink href={IP_API_PRIVACY_URL}>states</ExternalLink> that it does not log requests and discards
              what it is asked about once it has answered.
            </li>
            <li>
              OpenStreetMap (map tiles) and Google Fonts are loaded by your browser, so they see your IP address when a
              page loads. See the <ExternalLink href={OSM_PRIVACY_URL}>OpenStreetMap privacy policy</ExternalLink> and
              the <ExternalLink href={GOOGLE_FONTS_PRIVACY_URL}>Google Fonts privacy information</ExternalLink>.
            </li>
            <li>
              Apple Maps draws the maps in the app. Apple describes what it receives in{' '}
              <ExternalLink href={APPLE_MAPS_PRIVACY_URL}>Apple Maps &amp; Privacy</ExternalLink>.
            </li>
            <li>Google also handles anything you email to us, because our contact address is a Gmail account.</li>
            <li>
              People the group chooses to receive sighting alerts are emailed the details of each new sighting, including
              the observer&apos;s name, email address and notes.
            </li>
          </ul>
          <p className={P}>
            Maps and documents embedded in news articles may load content from other services, which then see your IP
            address.
          </p>
          <p className={P}>
            We share only what each provider needs, and they must protect it under their published privacy terms to a
            standard equal to the one in this notice, with two differences: Google may also use what it receives under its
            own privacy policy, and the lookup sent to ip-api.com travels over an unencrypted connection.
          </p>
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
              An account is kept until you delete it from &quot;My account&quot; or ask us to. That removes the account
              and the birds you follow. The sightings you sent keep your name and email unless you ask us to remove them
              too. An account that is never confirmed is removed once it is over 30 days old, when the next account is
              requested.
            </li>
            <li>
              Visit records, including IP addresses, are not deleted automatically. We keep them until the data is deleted.
            </li>
            <li>
              Our application log files are kept for up to 14 days. The server&apos;s system journal also keeps a copy
              until it is rotated. When something goes wrong, these logs can include IP addresses, email addresses and
              coordinates.
            </li>
            <li>
              The data we collect lives on our server and with the services listed above. When our server is deleted, the
              data on it is deleted. We keep no separate backups.
            </li>
            <li>
              Sightings stored by the app stay on your device until you delete them: swipe a sighting and choose
              &quot;Delete&quot; or &quot;Remove from history&quot;. This does not remove a sighting already sent to us.
              Deleting the app removes its queue and history.
            </li>
            <li>
              Your remembered name and email can stay in the Keychain after you delete the app. To erase them, switch the
              setting off on the sighting form before you delete the app. You don&apos;t need to send a sighting.
            </li>
          </ul>
        </Section>

        <Section title="Storage in your browser">
          <p className={P}>
            We do not use cookies. When you record a sighting you can switch on &quot;Remember my name and email on this
            device&quot;. If you do, your name and email are saved in your browser&apos;s local storage so the form is
            filled in next time. Remembering them doesn&apos;t send them anywhere, and switching it off deletes them.
            Your browser also notes whether you have seen the guide to recording several gulls, so it is not shown
            again. It also notes whether you have seen the introduction to accounts, or have signed in, so the
            introduction is not shown again. On a bird&apos;s record it notes whether you have switched off the journey
            animation, or switched it back on. If you sign in, your browser stores a login token with your name and email until you log out or it
            expires, after 30 days at the most.
          </p>
        </Section>

        <Section title="Your rights">
          <p className={P}>
            You can ask us for a copy of the data we hold about you, to correct it, or to delete it, and you can object to
            how we use it. Email us at{' '}
            <a href={`mailto:${CONTACT_EMAIL}`} className={LINK}>
              {CONTACT_EMAIL}
            </a>
            . If you are not happy with our answer, you can complain to the Information Commissioner&apos;s Office
            (ico.org.uk).
          </p>
          <p className={P}>
            You can withdraw consent at any time. Turn off the app&apos;s camera or location permission at any time in
            your device&apos;s Settings, stop email updates with the link in any of them, and email us to have your
            details or photos deleted.
          </p>
        </Section>

        <Section title="Changes">
          <p className={P}>If we change how we handle data, we will update this page and its date.</p>
        </Section>
      </article>
    </div>
  );
}
