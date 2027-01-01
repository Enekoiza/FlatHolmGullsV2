import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { PrivacyPage } from './PrivacyPage';

describe('PrivacyPage', () => {
  it('renders the notice with a way to contact the group', () => {
    render(<PrivacyPage />);

    expect(screen.getByRole('heading', { level: 1, name: 'Privacy notice' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Who receives your data' })).toBeInTheDocument();
    const links = screen.getAllByRole('link', { name: 'flatholmgulls@gmail.com' });
    expect(links.length).toBeGreaterThan(0);
    expect(links[0]).toHaveAttribute('href', 'mailto:flatholmgulls@gmail.com');
  });

  it('discloses the unencrypted lookup and the per-visit submission flags', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/unencrypted connection/i)).toBeInTheDocument();
    expect(screen.getByText(/submitted a sighting, a photo or an email address/i)).toBeInTheDocument();
  });

  it('mentions that the batch guide is remembered', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/whether you have seen the guide to recording several gulls/i)).toBeInTheDocument();
  });

  it('mentions that the account introduction is remembered', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/whether you have seen the introduction to accounts, or have signed in/i)).toBeInTheDocument();
  });

  it('mentions that the journey animation choice is remembered', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/whether you have switched off the journey animation/i)).toBeInTheDocument();
  });

  it('warns that original photos keep their location data', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/original file can be opened by anyone/i)).toBeInTheDocument();
  });

  it('says photos appear straight away on the website and in the app and an administrator can hide or delete them', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/appear on the website and in the app straight away, before anyone has checked them/i)).toBeInTheDocument();
    expect(screen.getByText(/administrator can hide or delete any photo/i)).toBeInTheDocument();
  });

  it('explains photo reports store nothing about the reporter and hidden or deleted photos may linger in caches', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/anyone can report a photo from the app, or email us about it/i)).toBeInTheDocument();
    expect(screen.getByText(/a report from the app does not store who sent it/i)).toBeInTheDocument();
    expect(screen.getByText(/we let the administrators know by email/i)).toBeInTheDocument();
    expect(screen.getByText(/hidden or deleted may stay visible for up to a year in browser, app or proxy caches/i)).toBeInTheDocument();
  });

  it('says the notice covers the website and the app', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/covers the website and the Flat Holm Gulls app/i)).toBeInTheDocument();
  });

  it('says sightings sent from the app record a visit', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/when you send a sighting from the app/i)).toBeInTheDocument();
  });

  it('explains when the app uses location and the camera', () => {
    render(<PrivacyPage />);
    expect(screen.getByRole('heading', { name: 'The app' })).toBeInTheDocument();
    expect(screen.getByText(/reads your location only when you tap/i)).toBeInTheDocument();
    expect(screen.getByText(/uses the camera only when you choose to take a photo/i)).toBeInTheDocument();
  });

  it('says the app removes photo metadata before upload', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/removes the photo's metadata \(EXIF\), including its GPS position/i)).toBeInTheDocument();
  });

  it('describes the offline queue and history', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/waiting to be sent are saved on your device/i)).toBeInTheDocument();
    expect(screen.getByText(/stays in the app's history/i)).toBeInTheDocument();
  });

  it('describes the details remembered in the Keychain', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/saved in the iOS Keychain/i)).toBeInTheDocument();
    expect(screen.getByText(/Switching it off in the app deletes them straight away/i)).toBeInTheDocument();
  });

  it('says app sightings count as sent from a mobile device', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/sightings sent from the app count as sent from one/i)).toBeInTheDocument();
    expect(screen.queryByText(/For the website we also record/i)).not.toBeInTheDocument();
  });

  it('lists what each provider receives', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/receives the email addresses we write to and the content of those emails/i)).toBeInTheDocument();
    expect(screen.getByText(/only the coordinates of a sighting/i)).toBeInTheDocument();
    expect(screen.getByText(/from people who send sightings from the app/i)).toBeInTheDocument();
    expect(screen.getByText(/Apple Maps draws the maps in the app/i)).toBeInTheDocument();
    expect(screen.getByText(/our contact address is a Gmail account/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Google Privacy Policy' })).toHaveAttribute(
      'href',
      'https://policies.google.com/privacy',
    );
    expect(screen.getByRole('link', { name: 'Google Fonts privacy information' })).toHaveAttribute(
      'href',
      'https://fonts.google.com/faq#privacy',
    );
  });

  it('states the protection given by third parties', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/to a standard equal to the one in this notice, with two differences/i)).toBeInTheDocument();
  });

  it('says people chosen to receive sighting alerts are emailed the observer details', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/including the observer's name, email address and notes/i)).toBeInTheDocument();
    expect(screen.getByText(/people the group chooses to receive sighting alerts/i)).toBeInTheDocument();
    expect(screen.queryByText(/site administrators who receive sighting alerts/i)).not.toBeInTheDocument();
  });

  it('explains how to delete data held by the app', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/choose "Delete" or "Remove from history"/i)).toBeInTheDocument();
    expect(screen.getByText(/switch the setting off on the sighting form before you delete the app/i)).toBeInTheDocument();
    expect(screen.queryByText(/and then save a sighting/i)).not.toBeInTheDocument();
  });

  it('explains how to withdraw permissions', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/camera or location permission at any time in your device's Settings/i)).toBeInTheDocument();
  });

  it('says error logs can include personal data', () => {
    render(<PrivacyPage />);
    expect(screen.getByText(/logs can include IP addresses, email addresses and coordinates/i)).toBeInTheDocument();
  });

  it('says why visits are recorded', () => {
    render(<PrivacyPage />);
    expect(
      screen.getByText(/count visitors, see where they come from and keep the service secure, including/i),
    ).toBeInTheDocument();
  });

  it('explains optional accounts, blocking and what deleting one keeps', () => {
    render(<PrivacyPage />);

    expect(screen.getByText(/password is stored only in a scrambled form/i)).toBeInTheDocument();
    expect(screen.getByText(/we can block an account/i)).toBeInTheDocument();
    expect(screen.getByText(/sightings you sent keep your name and email/i)).toBeInTheDocument();
    expect(screen.getByText(/never confirmed/i)).toBeInTheDocument();
    expect(screen.getByText(/if you sign in, your browser stores a login token/i)).toBeInTheDocument();
  });
});
