import { PageMeta } from '../components/PageMeta';
import { PrivacyPage } from '../pages/PrivacyPage';

export function PrivacyRoute() {
  return (
    <>
      <PageMeta
        title="Privacy notice"
        description="What personal data Flat Holm Gulls collects, why, who receives it, and how to ask us to change or delete it."
        path="/privacy"
      />
      <PrivacyPage />
    </>
  );
}
