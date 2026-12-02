using IDAO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Modelo;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Text;

namespace DAO
{
    public class DAOTrayecto :IDAOTrayecto
    {
        private readonly MyDBContext _context;

        public DAOTrayecto(MyDBContext c)
        {
            _context = c;
        }

        public Trayecto GetTrayecto(string nombre)
        {
            var connexio = _context.Database.GetDbConnection();
            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                consulta.CommandText = @"
                    SELECT
                        t.*,
                        eo.nom_es       AS nom_origen,
                        ed.nom_es       AS nom_desti,
                        u.email         AS u_email,
                        u.nom           AS u_nom,
                        u.password      AS u_password,
                        u.tipus         AS u_tipus,
                        u.data_registre AS u_dataregistre,
                        m.nom           AS m_nom
                    FROM trajecte t
                    JOIN estacio eo ON eo.id_es = t.estacio_origen_id
                    JOIN estacio ed ON ed.id_es = t.estacio_desti_id
                    LEFT JOIN usuari u ON u.id = t.usuari_id
                    LEFT JOIN mitja_transport m ON m.id = t.mitja_id
                    WHERE t.nom = :NOMBRE";

                consulta.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                Utils.CrearParametre(consulta, nombre, "NOMBRE", System.Data.DbType.String);

                using (var reader = consulta.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return LeerTrayecto(reader);
                    }
                }
            }

            return null;
        }

        public ObservableCollection<Trayecto> GetTrayectos(
            string origen = "",
            string destino = "",
            int offset = 0,
            int rows_per_page = -1,
            TimeSpan? horaSalida = null,     
            TimeSpan? horaLlegada = null)    
        {
            ObservableCollection<Trayecto> resultat = new ObservableCollection<Trayecto>();

            if (horaSalida.HasValue && horaLlegada.HasValue && horaLlegada.Value <= horaSalida.Value)
            {
                return resultat;
            }

            var connexio = _context.Database.GetDbConnection();
            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                string joinsHores = "";
                string filtresHores = "";

                if (horaSalida.HasValue)
                {
                    joinsHores += @"
                    JOIN parada po ON po.trajecte_id = t.id
                                  AND po.estacio_id = t.estacio_origen_id";
                    filtresHores += @"
                    AND TO_CHAR(po.hora_sortida, 'HH24:MI') >= :HORA_SORTIDA";
                }

                if (horaLlegada.HasValue)
                {
                    joinsHores += @"
                    JOIN parada pd ON pd.trajecte_id = t.id
                                  AND pd.estacio_id = t.estacio_desti_id";
                    filtresHores += @"
                    AND TO_CHAR(pd.hora_arribada, 'HH24:MI') <= :HORA_ARRIBADA";
                }

                if (horaSalida.HasValue && horaLlegada.HasValue)
                {
                    filtresHores += @"
                    AND pd.hora_arribada > po.hora_sortida";
                }

                consulta.CommandText = $@"
                    SELECT
                    t.*,
                    eo.nom_es       AS nom_origen,
                    ed.nom_es       AS nom_desti,
                    u.email         AS u_email,
                    u.nom           AS u_nom,
                    u.password      AS u_password,
                    u.tipus         AS u_tipus,
                    u.data_registre AS u_dataregistre,
                    m.nom           AS m_nom
                    FROM trajecte t
                    JOIN estacio eo ON eo.id_es = t.estacio_origen_id
                    JOIN estacio ed ON ed.id_es = t.estacio_desti_id
                    LEFT JOIN usuari u ON u.id = t.usuari_id
                    LEFT JOIN mitja_transport m ON m.id = t.mitja_id
                    {joinsHores}
                    WHERE UPPER(eo.nom_es) LIKE UPPER(:ORIGEN)
                    AND UPPER(ed.nom_es) LIKE UPPER(:DESTI)
                    {filtresHores}
                    ORDER BY t.id";

                if (rows_per_page > 0)
                {
                    consulta.CommandText += $" offset {offset} rows fetch next {rows_per_page} rows only";
                }

                consulta.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                Utils.CrearParametre(consulta, "%" + origen + "%", "ORIGEN", System.Data.DbType.String);
                Utils.CrearParametre(consulta, "%" + destino + "%", "DESTI", System.Data.DbType.String);

                if (horaSalida.HasValue)
                {
                    Utils.CrearParametre(consulta, horaSalida.Value.ToString(@"hh\:mm"), "HORA_SORTIDA", System.Data.DbType.String);
                }
                if (horaLlegada.HasValue)
                {
                    Utils.CrearParametre(consulta, horaLlegada.Value.ToString(@"hh\:mm"), "HORA_ARRIBADA", System.Data.DbType.String);
                }

                using (var reader = consulta.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        resultat.Add(LeerTrayecto(reader));
                    }
                }
            }

            return resultat;
        }

        public ObservableCollection<Trayecto> GetTrayectosValidados(
            string origen = "",
            string destino = "",
            int offset = 0,
            int rows_per_page = -1,
            TimeSpan? horaSalida = null,
            TimeSpan? horaLlegada = null)
        {
            ObservableCollection<Trayecto> resultat = new ObservableCollection<Trayecto>();

            if (horaSalida.HasValue && horaLlegada.HasValue && horaLlegada.Value <= horaSalida.Value)
            {
                return resultat;
            }

            var connexio = _context.Database.GetDbConnection();
            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                string filtreHoraDirecto = "";
                string filtreHoraTransbordo = "";

                if (horaSalida.HasValue)
                {
                    filtreHoraDirecto += " AND TO_CHAR(NVL(po.hora_sortida, po.hora_arribada), 'HH24:MI') >= :HORA_SORTIDA";
                    filtreHoraTransbordo += " AND TO_CHAR(NVL(p1_orig.hora_sortida, p1_orig.hora_arribada), 'HH24:MI') >= :HORA_SORTIDA";
                }

                if (horaLlegada.HasValue)
                {
                    filtreHoraDirecto += " AND TO_CHAR(NVL(pd.hora_arribada, pd.hora_sortida), 'HH24:MI') <= :HORA_ARRIBADA";
                    filtreHoraTransbordo += " AND TO_CHAR(NVL(p2_dest.hora_arribada, p2_dest.hora_sortida), 'HH24:MI') <= :HORA_ARRIBADA";
                }

                if (horaSalida.HasValue && horaLlegada.HasValue)
                {
                    filtreHoraDirecto += " AND TO_CHAR(NVL(pd.hora_arribada, pd.hora_sortida), 'HH24:MI') > TO_CHAR(NVL(po.hora_sortida, po.hora_arribada), 'HH24:MI')";
                    filtreHoraTransbordo += " AND TO_CHAR(NVL(p2_dest.hora_arribada, p2_dest.hora_sortida), 'HH24:MI') > TO_CHAR(NVL(p1_orig.hora_sortida, p1_orig.hora_arribada), 'HH24:MI')";
                }

                string sqlFallbackSinParadas = "";
                if (!horaSalida.HasValue && !horaLlegada.HasValue)
                {
                    sqlFallbackSinParadas = @"
            UNION
            SELECT
                0 AS tipus_ruta,
                t.id AS t1_id,
                t.nom AS t1_nom,
                t.datacreacio AS datacreacio,
                t.mitja_id AS m1_id,
                m1.nom AS m1_nom,
                eo.id_es AS orig_id,
                eo.nom_es AS orig_nom,
                NULL AS trans_nom,
                ed.id_es AS dest_id,
                ed.nom_es AS dest_nom,
                NULL AS h1_sortida,
                NULL AS h1_arribada_trans,
                NULL AS t2_id,
                NULL AS t2_nom,
                NULL AS m2_id,
                NULL AS m2_nom,
                NULL AS h2_sortida_trans,
                NULL AS h2_arribada
            FROM trajecte t
            JOIN estacio eo ON eo.id_es = t.estacio_origen_id
            JOIN estacio ed ON ed.id_es = t.estacio_desti_id
            LEFT JOIN mitja_transport m1 ON m1.id = t.mitja_id
            WHERE t.validat = 1
              AND UPPER(eo.nom_es) LIKE UPPER(:ORIGEN)
              AND UPPER(ed.nom_es) LIKE UPPER(:DESTI)";
                }

                string sqlTransbordos = "";
                if (!string.IsNullOrWhiteSpace(origen) || !string.IsNullOrWhiteSpace(destino))
                {
                    sqlTransbordos = $@"
            UNION ALL
            SELECT
                1 AS tipus_ruta,
                t1.id AS t1_id,
                t1.nom AS t1_nom,
                t1.datacreacio AS datacreacio,
                t1.mitja_id AS m1_id,
                m1.nom AS m1_nom,
                eo.id_es AS orig_id,
                eo.nom_es AS orig_nom,
                et.nom_es AS trans_nom,
                ed.id_es AS dest_id,
                ed.nom_es AS dest_nom,
                TO_CHAR(NVL(p1_orig.hora_sortida, p1_orig.hora_arribada), 'HH24:MI') AS h1_sortida,
                TO_CHAR(NVL(p1_trans.hora_arribada, p1_trans.hora_sortida), 'HH24:MI') AS h1_arribada_trans,
                t2.id AS t2_id,
                t2.nom AS t2_nom,
                t2.mitja_id AS m2_id,
                m2.nom AS m2_nom,
                TO_CHAR(NVL(p2_trans.hora_sortida, p2_trans.hora_arribada), 'HH24:MI') AS h2_sortida_trans,
                TO_CHAR(NVL(p2_dest.hora_arribada, p2_dest.hora_sortida), 'HH24:MI') AS h2_arribada
            FROM trajecte t1
            JOIN parada p1_orig ON p1_orig.trajecte_id = t1.id
            JOIN parada p1_trans ON p1_trans.trajecte_id = t1.id AND p1_orig.ordre < p1_trans.ordre
            JOIN estacio eo ON eo.id_es = p1_orig.estacio_id
            JOIN estacio et ON et.id_es = p1_trans.estacio_id
            JOIN parada p2_trans ON p2_trans.estacio_id = et.id_es
            JOIN trajecte t2 ON t2.id = p2_trans.trajecte_id AND t2.id <> t1.id
            JOIN parada p2_dest ON p2_dest.trajecte_id = t2.id AND p2_trans.ordre < p2_dest.ordre
            JOIN estacio ed ON ed.id_es = p2_dest.estacio_id
            LEFT JOIN mitja_transport m1 ON m1.id = t1.mitja_id
            LEFT JOIN mitja_transport m2 ON m2.id = t2.mitja_id
            WHERE t1.validat = 1
              AND t2.validat = 1
              AND UPPER(eo.nom_es) LIKE UPPER(:ORIGEN)
              AND UPPER(ed.nom_es) LIKE UPPER(:DESTI)
              AND NVL(p1_trans.hora_arribada, p1_trans.hora_sortida) IS NOT NULL
              AND NVL(p2_trans.hora_sortida, p2_trans.hora_arribada) IS NOT NULL
              AND TO_CHAR(NVL(p2_trans.hora_sortida, p2_trans.hora_arribada), 'HH24:MI') >= TO_CHAR(NVL(p1_trans.hora_arribada, p1_trans.hora_sortida), 'HH24:MI')
              {filtreHoraTransbordo}";
                }

                var sql = new StringBuilder($@"
            SELECT * FROM (
                SELECT
                    0 AS tipus_ruta,
                    t.id AS t1_id,
                    t.nom AS t1_nom,
                    t.datacreacio AS datacreacio,
                    t.mitja_id AS m1_id,
                    m1.nom AS m1_nom,
                    eo.id_es AS orig_id,
                    eo.nom_es AS orig_nom,
                    NULL AS trans_nom,
                    ed.id_es AS dest_id,
                    ed.nom_es AS dest_nom,
                    TO_CHAR(NVL(po.hora_sortida, po.hora_arribada), 'HH24:MI') AS h1_sortida,
                    NULL AS h1_arribada_trans,
                    NULL AS t2_id,
                    NULL AS t2_nom,
                    NULL AS m2_id,
                    NULL AS m2_nom,
                    NULL AS h2_sortida_trans,
                    TO_CHAR(NVL(pd.hora_arribada, pd.hora_sortida), 'HH24:MI') AS h2_arribada
                FROM trajecte t
                JOIN parada po ON po.trajecte_id = t.id
                JOIN parada pd ON pd.trajecte_id = t.id AND po.ordre < pd.ordre
                JOIN estacio eo ON eo.id_es = po.estacio_id
                JOIN estacio ed ON ed.id_es = pd.estacio_id
                LEFT JOIN mitja_transport m1 ON m1.id = t.mitja_id
                WHERE t.validat = 1
                  AND UPPER(eo.nom_es) LIKE UPPER(:ORIGEN)
                  AND UPPER(ed.nom_es) LIKE UPPER(:DESTI)
                  {filtreHoraDirecto}
                {sqlFallbackSinParadas}
                {sqlTransbordos}
            )
            ORDER BY tipus_ruta ASC, t1_id ASC");

                if (rows_per_page > 0)
                {
                    sql.Append($" offset {offset} rows fetch next {rows_per_page} rows only");
                }

                consulta.CommandText = sql.ToString();
                consulta.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                Utils.CrearParametre(consulta, "%" + origen + "%", "ORIGEN", System.Data.DbType.String);
                Utils.CrearParametre(consulta, "%" + destino + "%", "DESTI", System.Data.DbType.String);

                if (horaSalida.HasValue)
                {
                    Utils.CrearParametre(consulta, horaSalida.Value.ToString(@"hh\:mm"), "HORA_SORTIDA", System.Data.DbType.String);
                }
                if (horaLlegada.HasValue)
                {
                    Utils.CrearParametre(consulta, horaLlegada.Value.ToString(@"hh\:mm"), "HORA_ARRIBADA", System.Data.DbType.String);
                }

                using (var reader = consulta.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        bool esTransbordo = Convert.ToInt32(reader["tipus_ruta"]) == 1;
                        int t1Id = Convert.ToInt32(reader["t1_id"]);
                        string t1Nom = reader["t1_nom"].ToString();
                        DateTime dataCreacio = Convert.ToDateTime(reader["datacreacio"]);

                        int m1Id = reader.IsDBNull(reader.GetOrdinal("m1_id")) ? 0 : Convert.ToInt32(reader["m1_id"]);
                        string m1Nom = reader.IsDBNull(reader.GetOrdinal("m1_nom")) ? "No especificado" : reader["m1_nom"].ToString();

                        string origNom = reader["orig_nom"].ToString();
                        string destNom = reader["dest_nom"].ToString();
                        string h1Sortida = reader.IsDBNull(reader.GetOrdinal("h1_sortida")) ? "--:--" : reader["h1_sortida"].ToString();
                        string h2Arribada = reader.IsDBNull(reader.GetOrdinal("h2_arribada")) ? "--:--" : reader["h2_arribada"].ToString();

                        Trayecto trayecto;

                        if (!esTransbordo)
                        {
                            var medio = new MedioTransporte(m1Nom) { Id = m1Id };
                            trayecto = new Trayecto(t1Nom, dataCreacio, medio)
                            {
                                Id = t1Id,
                                Validado = true,
                                TieneTransbordo = false,
                                EsTransporteMultiple = false,
                                Origen = new Estacion(Convert.ToInt32(reader["orig_id"]), origNom, 0, 0, null),
                                Destino = new Estacion(Convert.ToInt32(reader["dest_id"]), destNom, 0, 0, null),
                                DetalleTramos = $"Trayecto directo: {origNom} ({h1Sortida}) -> {destNom} ({h2Arribada}) [{m1Nom}]"
                            };
                        }
                        else
                        {
                            string t2Nom = reader["t2_nom"].ToString();
                            int m2Id = reader.IsDBNull(reader.GetOrdinal("m2_id")) ? 0 : Convert.ToInt32(reader["m2_id"]);
                            string m2Nom = reader.IsDBNull(reader.GetOrdinal("m2_nom")) ? "No especificado" : reader["m2_nom"].ToString();
                            string transNom = reader["trans_nom"].ToString();
                            string h1ArribadaTrans = reader["h1_arribada_trans"].ToString();
                            string h2SortidaTrans = reader["h2_sortida_trans"].ToString();

                            bool esMultiple = m1Id != m2Id;

                            var medio1 = new MedioTransporte(m1Nom) { Id = m1Id };
                            var medio2 = new MedioTransporte(m2Nom) { Id = m2Id };

                            trayecto = new Trayecto($"{t1Nom} + {t2Nom} (Transbordo en {transNom})", dataCreacio, medio1)
                            {
                                Id = t1Id,
                                Validado = true,
                                TieneTransbordo = true,
                                EsTransporteMultiple = esMultiple,
                                EstacionTransbordo = transNom,
                                Medio2 = medio2,
                                Origen = new Estacion(Convert.ToInt32(reader["orig_id"]), origNom, 0, 0, null),
                                Destino = new Estacion(Convert.ToInt32(reader["dest_id"]), destNom, 0, 0, null),
                                DetalleTramos =
                                    $"Tramo 1 ({t1Nom}): {origNom} ({h1Sortida}) -> {transNom} ({h1ArribadaTrans}) [{m1Nom}]\n" +
                                    $"Transbordo en: {transNom}\n" +
                                    $"Tramo 2 ({t2Nom}): {transNom} ({h2SortidaTrans}) -> {destNom} ({h2Arribada}) [{m2Nom}]"
                            };
                        }

                        resultat.Add(trayecto);
                    }
                }
            }

            return resultat;
        }
        private Trayecto LeerTrayecto(DbDataReader reader)
        {
            int id = Convert.ToInt32(reader["id"]);
            string nom = reader.GetString(reader.GetOrdinal("nom"));
            DateTime data = reader.GetDateTime(reader.GetOrdinal("datacreacio"));

            Usuario usuario = null;
            int ordUsu = reader.GetOrdinal("usuari_id");
            if (!reader.IsDBNull(ordUsu))
            {
                string tipoStr = reader.IsDBNull(reader.GetOrdinal("u_tipus"))
                    ? " " : reader.GetString(reader.GetOrdinal("u_tipus"));

                usuario = new Usuario(
                    Convert.ToInt32(reader[ordUsu]),
                    reader.GetString(reader.GetOrdinal("u_email")),
                    reader.GetString(reader.GetOrdinal("u_nom")),
                    reader.GetString(reader.GetOrdinal("u_password")),
                    tipoStr.Length > 0 ? tipoStr[0] : ' ',
                    reader.GetDateTime(reader.GetOrdinal("u_dataregistre")));
            }

            MedioTransporte medio = null;
            int ordMitja = reader.GetOrdinal("mitja_id");
            if (!reader.IsDBNull(ordMitja))
            {
                medio = new MedioTransporte(
                    reader.GetString(reader.GetOrdinal("m_nom")));
                medio.Id = Convert.ToInt32(reader[ordMitja]);
            }

            var trayecto = new Trayecto(nom, data, medio);
            trayecto.Id = id;

            int ordValidat = reader.GetOrdinal("validat");
            trayecto.Validado = !reader.IsDBNull(ordValidat) && Convert.ToInt32(reader[ordValidat]) == 1;

            trayecto.Origen = new Estacion(
                Convert.ToInt32(reader["estacio_origen_id"]),
                reader.GetString(reader.GetOrdinal("nom_origen")),
                0, 0, null);

            trayecto.Destino = new Estacion(
                Convert.ToInt32(reader["estacio_desti_id"]),
                reader.GetString(reader.GetOrdinal("nom_desti")),
                0, 0, null);

            return trayecto;
        }

        public int GetNumeroTrayectos(string id_filtre, string nom_filtre)
        {
            var connexio = _context.Database.GetDbConnection();
            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                consulta.CommandText = @"select count(1) from trajecte
                                  where (:ID_TEXT = -1 or id = :ID_TEXT)
                                    and upper(nom) like upper(:NOM_TEXT)";

                consulta.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                int id_filtre_int = -1;
                if (!Int32.TryParse(id_filtre, out id_filtre_int))
                {
                    id_filtre_int = -1;
                }

                Utils.CrearParametre(consulta, id_filtre_int, "ID_TEXT", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, "%" + nom_filtre + "%", "NOM_TEXT", System.Data.DbType.String);

                return Convert.ToInt32(consulta.ExecuteScalar());
            }
        }

        public bool InsertTrayecto(Trayecto t)
        {
            var connexio = _context.Database.GetDbConnection();

            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            var transaccio = _context.Database.CurrentTransaction;
            if (transaccio == null) throw new Exception("NO TRANSACTION");

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                consulta.CommandText = @"insert into trajecte (
                            ID,
                            NOM,
                            DATACREACIO,
                            VALIDAT,
                            MITJA_ID,
                            ESTACIO_ORIGEN_ID,
                            ESTACIO_DESTI_ID
                        ) values (
                            (select nvl(max(id), 0) + 1 from trajecte),
                            :NOM,
                            :DATACREACIO,
                            :VALIDAT,
                            :MITJA_ID,
                            :ORIGEN_ID,
                            :DESTI_ID
                        ) returning id into :NEW_ID";

                consulta.Transaction = transaccio.GetDbTransaction();

                Utils.CrearParametre(consulta, t.Nombre, "NOM", System.Data.DbType.String);
                Utils.CrearParametre(consulta, t.FechaCreacion, "DATACREACIO", System.Data.DbType.Date);
                Utils.CrearParametre(consulta, t.Validado ? 1 : 0, "VALIDAT", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Medio?.Id, "MITJA_ID", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Origen?.Id, "ORIGEN_ID", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Destino?.Id, "DESTI_ID", System.Data.DbType.Int32);

                var pId = consulta.CreateParameter();
                pId.ParameterName = "NEW_ID";
                pId.DbType = System.Data.DbType.Int32;
                pId.Direction = System.Data.ParameterDirection.Output;
                consulta.Parameters.Add(pId);

                int numeroFilesAfectades = consulta.ExecuteNonQuery();

                if (numeroFilesAfectades != 1)
                {
                    transaccio.Rollback();
                    return false;
                }
                else
                {
                    t.Id = Convert.ToInt32(pId.Value);
                    return true;
                }
            }
        }

        public bool UpdateTrayecto(Trayecto t)
        {
            var connexio = _context.Database.GetDbConnection();

            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            var transaccio = _context.Database.CurrentTransaction;
            if (transaccio == null) throw new Exception("NO TRANSACTION");

            using (var consulta = connexio.CreateCommand())
            {
                if (consulta is OracleCommand oc)
                {
                    oc.BindByName = true;
                }

                consulta.CommandText = @"update trajecte
                            set nom = :NOM,
                                datacreacio = :DATACREACIO,
                                validat = :VALIDAT,
                                mitja_id = :MITJA_ID,
                                estacio_origen_id = :ORIGEN_ID,
                                estacio_desti_id = :DESTI_ID
                          where id = :ID";

                consulta.Transaction = transaccio.GetDbTransaction();

                Utils.CrearParametre(consulta, t.Nombre, "NOM", System.Data.DbType.String);
                Utils.CrearParametre(consulta, t.FechaCreacion, "DATACREACIO", System.Data.DbType.Date);
                Utils.CrearParametre(consulta, t.Validado ? 1 : 0, "VALIDAT", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Medio?.Id, "MITJA_ID", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Origen?.Id, "ORIGEN_ID", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Destino?.Id, "DESTI_ID", System.Data.DbType.Int32);
                Utils.CrearParametre(consulta, t.Id, "ID", System.Data.DbType.Int32);

                int numeroFilesAfectades = consulta.ExecuteNonQuery();

                if (numeroFilesAfectades != 1)
                {
                    transaccio.Rollback();
                    return false;
                }
                else
                {
                    return true;
                }
            }
        }

        public bool DeleteTrayecto(int id)
        {
            var connexio = _context.Database.GetDbConnection();

            if (connexio.State == System.Data.ConnectionState.Closed)
            {
                connexio.Open();
            }

            var transaccio = _context.Database.CurrentTransaction;
            if (transaccio == null) throw new Exception("NO TRANSACTION");

            using (var consulta = connexio.CreateCommand())
            {
                consulta.CommandText = @"delete from trajecte where id = :ID";

                consulta.Transaction = transaccio.GetDbTransaction();

                Utils.CrearParametre(consulta, id, "ID", System.Data.DbType.Int32);

                int numeroFilesAfectades = consulta.ExecuteNonQuery();
                return numeroFilesAfectades == 1;
            }
        }
    }
}
