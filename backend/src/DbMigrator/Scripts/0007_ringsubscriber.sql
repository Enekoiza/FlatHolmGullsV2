CREATE TABLE IF NOT EXISTS `ringsubscriber` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `MetalRing` varchar(20) NOT NULL,
  `Email` varchar(255) NOT NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT 1,
  `CreatedTs` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_RingSubscriber_Ring_Email` (`MetalRing`, `Email`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;

INSERT IGNORE INTO `ringsubscriber` (`MetalRing`, `Email`, `IsActive`, `CreatedTs`)
SELECT DISTINCT `MetalRing`, `Email`, 1, NOW(6)
FROM `spotlog`
WHERE `Email` IS NOT NULL AND `Email` <> '' AND `MetalRing` IS NOT NULL;
