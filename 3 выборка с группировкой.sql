-- Вывод статистики заболеваний по каждому пациенту, отсортированный по убыванию общего числа обращений

USE [Norbit DB]
GO

SELECT [policy_number]
      ,SUM(CASE WHEN [is_removed] = 0 THEN 1 ELSE 0 END) AS АктивныхДиагнозов
      ,SUM(CASE WHEN [is_removed] = 1 THEN 1 ELSE 0 END) AS СнятыхДиагнозов
      ,COUNT(*) AS ВсегоОбращений
  FROM [dbo].[diagnoses]
 GROUP BY [policy_number]
 ORDER BY ВсегоОбращений DESC
GO
