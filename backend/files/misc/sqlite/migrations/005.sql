/*
 * Whether the {{ }} Hyperlambda in a snippet is executed when the snippet is used as context.
 *
 * Off for every snippet, those that already exist included, since snippets also come from crawled
 * websites, imported files and users without root access. Only root can turn it on.
 *
 * Notice, on re-runs this fails since the column already exists, which the runner ignores.
 */
alter table ml_training_snippets add column executable integer not null default 0;
