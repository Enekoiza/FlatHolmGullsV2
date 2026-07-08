import type { Gull, Sighting, Status } from '../types';

const mk = (
  id: string,
  date: string,
  location: string,
  lat: number,
  lon: number,
  observer: string,
  status: Status,
  note = '',
  time = '',
  email = '',
): Sighting => ({ id, date, location, lat, lon, observer, status, note, time, email });

export const seedGulls: Gull[] = [
  {
    ring: 'Green AB12',
    metal: 'GBT·FH12345',
    species: 'Lesser Black-backed Gull',
    ringed: '2019-06-14',
    sightings: [
      mk('g1s1', '2019-06-14', 'Flat Holm, Wales', 51.3783, -3.1206, 'Flat Holm Ringing Group', 'Verified', 'Ringed as a chick in the colony.', '', 'ring@flatholm.org.uk'),
      mk('g1s2', '2019-09-12', 'Porto, Portugal', 41.1496, -8.611, 'Ana Ferreira', 'Verified', 'Resting on the Douro estuary.', '08:20', 'a.ferreira@aves.pt'),
      mk('g1s3', '2020-02-03', 'Casablanca, Morocco', 33.5731, -7.5898, 'Youssef Benali', 'Verified', 'Fishing harbour, full adult plumage.', '16:05', 'y.benali@gmail.com'),
      mk('g1s4', '2020-07-18', 'Gloucester, England', 51.8642, -2.238, 'Mari Hughes', 'Verified', 'Feeding at the landfill with 200+ gulls.', '11:40', 'm.hughes@gmail.com'),
      mk('g1s5', '2021-11-25', 'Nazaré, Portugal', 39.6009, -9.0705, 'Ana Ferreira', 'Verified', 'Beachfront, ring read with scope.', '09:15', 'a.ferreira@aves.pt'),
      mk('g1s6', '2023-03-08', 'Rabat, Morocco', 34.0209, -6.8416, 'Youssef Benali', 'Verified', 'Bou Regreg estuary.', '07:50', 'y.benali@gmail.com'),
      mk('g1s7', '2024-05-19', 'Cardiff Bay, Wales', 51.4649, -3.1657, 'Eneko Aierbe', 'Verified', 'Back in the Channel for the breeding season.', '18:30', 'eneko@flatholm.org.uk'),
    ],
  },
  {
    ring: 'Orange K7',
    metal: 'GBT·FH20881',
    species: 'Herring Gull',
    ringed: '2020-06-20',
    sightings: [
      mk('g2s1', '2020-06-20', 'Flat Holm, Wales', 51.3783, -3.1206, 'Flat Holm Ringing Group', 'Verified', 'Ringed as a chick.', '', 'ring@flatholm.org.uk'),
      mk('g2s2', '2020-08-14', 'Weston-super-Mare, England', 51.346, -2.977, 'Rhys Palmer', 'Verified', 'On the beach at low tide.', '13:10', 'r.palmer@gmail.com'),
      mk('g2s3', '2021-01-02', 'Bristol Docks, England', 51.449, -2.594, 'Rhys Palmer', 'Verified', 'Harbourside car park.', '10:00', 'r.palmer@gmail.com'),
      mk('g2s4', '2022-10-11', 'A Coruña, Spain', 43.3623, -8.4115, 'Lucía Gómez', 'Verified', 'Harbour wall.', '15:25', 'l.gomez@seo.es'),
      mk('g2s5', '2023-04-30', 'Brest, France', 48.3904, -4.4861, 'Camille Roux', 'Pending', 'Awaiting confirmation of ring code.', '12:45', 'c.roux@lpo.fr'),
    ],
  },
  {
    ring: 'White P342',
    metal: 'GBT·FH09004',
    species: 'Great Black-backed Gull',
    ringed: '2018-06-30',
    sightings: [
      mk('g3s1', '2018-06-30', 'Flat Holm, Wales', 51.3783, -3.1206, 'Flat Holm Ringing Group', 'Verified', 'Ringed as a chick.', '', 'ring@flatholm.org.uk'),
      mk('g3s2', '2018-09-22', 'Vigo, Spain', 42.2406, -8.7207, 'Lucía Gómez', 'Verified', 'Fishing port.', '09:40', 'l.gomez@seo.es'),
      mk('g3s3', '2019-12-15', 'Lisbon, Portugal', 38.7223, -9.1393, 'Ana Ferreira', 'Verified', 'Tagus estuary.', '08:05', 'a.ferreira@aves.pt'),
      mk('g3s4', '2021-06-03', 'Newlyn, Cornwall', 50.1029, -5.549, 'Mari Hughes', 'Verified', 'Fish market.', '07:20', 'm.hughes@gmail.com'),
      mk('g3s5', '2023-08-27', 'Ouistreham, France', 49.2775, -0.256, 'Camille Roux', 'Pending', 'Ferry terminal.', '17:00', 'c.roux@lpo.fr'),
    ],
  },
  {
    ring: 'Yellow C09',
    metal: 'GBT·FH31220',
    species: 'Lesser Black-backed Gull',
    ringed: '2021-06-11',
    sightings: [
      mk('g4s1', '2021-06-11', 'Flat Holm, Wales', 51.3783, -3.1206, 'Flat Holm Ringing Group', 'Verified', 'Ringed as a chick.', '', 'ring@flatholm.org.uk'),
      mk('g4s2', '2021-09-19', 'Faro, Portugal', 37.0194, -7.9304, 'Ana Ferreira', 'Verified', 'Ria Formosa lagoon.', '16:30', 'a.ferreira@aves.pt'),
      mk('g4s3', '2022-02-05', 'Agadir, Morocco', 30.4278, -9.5981, 'Youssef Benali', 'Verified', 'Commercial port.', '15:10', 'y.benali@gmail.com'),
      mk('g4s4', '2023-07-14', 'Barry, Wales', 51.399, -3.283, 'Eneko Aierbe', 'Pending', 'Seen from the island boat.', '19:05', 'eneko@flatholm.org.uk'),
    ],
  },
];
