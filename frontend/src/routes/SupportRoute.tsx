import { PageMeta } from '../components/PageMeta';
import { SupportPage } from '../pages/SupportPage';

export function SupportRoute() {
  return (
    <>
      <PageMeta
        title="Support"
        description="Get help with the Flat Holm Gulls website and app, or contact us about a sighting."
        path="/support"
      />
      <SupportPage />
    </>
  );
}
